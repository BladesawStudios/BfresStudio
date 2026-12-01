using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The menu a right click on a texture opens: the format it is stored in and the ones it can be stored in instead, with <see cref="TextureChannelMenu"/> for its channels.</summary>
/// <remarks>
/// Only the formats and colour spaces the game's texture files can hold are listed. A texture added from a picture can also go back to the automatic choice. A texture whose format cannot be changed gets a line saying why.
/// The edit that was picked is handed back rather than made, so the list being drawn does not change under the loop that draws it.
/// </remarks>
public static class TextureFormatMenu
{
    // Opens on a right click of the previous item.
    public static ModelEdit? Draw(StudioState state, TextureInfo texture, int index)
    {
        if (!PopupMenu.Begin($"textureMenu{index}", 250f, context: true)) return null;
        ImGui.TextDisabled(texture.Name);
        ImGui.Separator();
        ModelEdit? edit = null;
        if (state.Document?.Editor is null) Note("This file cannot be edited.");
        else if (texture.Stored is not { } stored) Note("Arrays, volumes and raw data can't be reformatted.");
        else edit = Formats(state.Game, texture, stored) ?? Channels(texture, stored);
        PopupMenu.End();
        return edit;
    }

    private static ModelEdit? Formats(TextureGame? game, TextureInfo texture, StoredFormat stored)
    {
        StoredFormat current = texture.Source?.Plan.Target ?? stored, start = texture.Source?.Base.Target ?? stored;
        ModelEdit? edit = null;
        if (texture.Source is { HasAutomatic: true } source)
        {
            bool automatic = current == start && source.Plan.Swizzle == source.Base.Swizzle;
            if (ImGui.MenuItem("Automatic", Label(start), automatic) && !automatic) edit = new SetTextureFormat(texture.Name, null);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(source.Base.Why);
            ImGui.Separator();
        }
        else
        {
            Note("Smaller formats lose detail.");
            ImGui.Separator();
        }

        foreach (string family in FormatChoices.Plain) edit = Row(game, texture.Name, family, current, start) ?? edit;
        bool astc = current.Family.StartsWith("ASTC_", StringComparison.Ordinal);
        if (ImGui.BeginMenu(astc ? $"ASTC ({current.Family[5..]})###astc" : "ASTC###astc"))
        {
            foreach (string family in FormatChoices.Astc) edit = Row(game, texture.Name, family, current, start) ?? edit;
            ImGui.EndMenu();
        }

        // Only where the format comes both ways.
        StoredFormat other = current with { Srgb = !current.Srgb };
        if (!FormatChoices.CanStore(game, current) || !FormatChoices.CanStore(game, other)) return edit;
        ImGui.Separator();
        if (ImGui.MenuItem("sRGB colour", "", current.Srgb)) edit = new SetTextureFormat(texture.Name, other);
        return edit;
    }

    private static ModelEdit? Channels(TextureInfo texture, StoredFormat stored)
    {
        // A format that cannot be read back has no mapping to change.
        string? swizzle = texture.Source?.Plan.Swizzle ?? texture.Layout?.Swizzle;
        if (swizzle is null) return null;
        return TextureChannelMenu.Draw(texture.Name, (texture.Source?.Plan.Target ?? stored).Family, swizzle);
    }

    private static ModelEdit? Row(TextureGame? game, string name, string family, StoredFormat current, StoredFormat start)
    {
        bool picked = family == current.Family;
        string cost = $"{"RGBA"[..FormatChoices.Channels(family)]}, {FormatChoices.BitsPerPixel(family):0.##} bpp";
        return ImGui.MenuItem(family.Replace('_', ' '), cost, picked) && !picked ? new SetTextureFormat(name, FormatChoices.Pick(game, family, current, start)) : null;
    }

    private static string Label(StoredFormat format) => format.Family.Replace('_', ' ') + (format.Srgb ? " sRGB" : "");

    // A menu fits its content, so notes need their own wrap width.
    private static void Note(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 260f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }
}
