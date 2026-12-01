using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The menu a right click on a texture opens: the format it is stored in, and the ones it can be stored in instead.</summary>
/// <remarks>
/// Only the formats and colour spaces the game's texture files can hold are listed. A texture added from a picture can also go back to the automatic choice. A texture whose format cannot be changed gets a line saying why.
/// The edit that was picked is handed back rather than made, so the list being drawn does not change under the loop that draws it.
/// </remarks>
public static class TextureFormatMenu
{
    // Opens on a right click of the item before it.
    public static ModelEdit? Draw(StudioState state, TextureInfo texture, int index)
    {
        if (!PopupMenu.Begin($"textureMenu{index}", 250f, context: true)) return null;
        ImGui.TextDisabled(texture.Name);
        ImGui.Separator();
        ModelEdit? edit = null;
        if (state.Document?.Editor is null) Note("This file cannot be edited.");
        else if (texture.Shared) Note("This texture is in the game's texture files, not in this file, so its format cannot be changed here.");
        else if (texture.Stored is not { } stored) Note("This texture's format cannot be changed: it is an array, a volume, or data a picture cannot hold.");
        else edit = Formats(state.Game, texture, stored);
        PopupMenu.End();
        return edit;
    }

    private static ModelEdit? Formats(TextureGame? game, TextureInfo texture, StoredFormat stored)
    {
        StoredFormat current = texture.Source?.Plan.Target ?? stored, start = texture.Source?.Base.Target ?? stored;
        ModelEdit? edit = null;
        if (texture.Source is { HasAutomatic: true } source)
        {
            bool automatic = current == start;
            if (ImGui.MenuItem("Automatic", Label(start), automatic) && !automatic) edit = new SetTextureFormat(texture.Name, null);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(source.Base.Why);
            ImGui.Separator();
        }
        else
        {
            Note("Encodes what the file holds again; a smaller format loses detail.");
            ImGui.Separator();
        }

        foreach (string family in FormatChoices.Plain) edit = Row(game, texture.Name, family, current, start) ?? edit;
        bool astc = current.Family.StartsWith("ASTC_", StringComparison.Ordinal);
        if (ImGui.BeginMenu(astc ? $"ASTC ({current.Family[5..]})###astc" : "ASTC###astc"))
        {
            foreach (string family in FormatChoices.Astc) edit = Row(game, texture.Name, family, current, start) ?? edit;
            ImGui.EndMenu();
        }

        // Offered only where the format comes both ways.
        StoredFormat other = current with { Srgb = !current.Srgb };
        if (!FormatChoices.CanStore(game, current) || !FormatChoices.CanStore(game, other)) return edit;
        ImGui.Separator();
        if (ImGui.MenuItem("sRGB colour", "", current.Srgb)) edit = new SetTextureFormat(texture.Name, other);
        return edit;
    }

    // One family with the channels it holds and what a pixel of it costs.
    private static ModelEdit? Row(TextureGame? game, string name, string family, StoredFormat current, StoredFormat start)
    {
        bool picked = family == current.Family;
        string cost = $"{"RGBA"[..FormatChoices.Channels(family)]}, {FormatChoices.BitsPerPixel(family):0.##} bpp";
        return ImGui.MenuItem(family.Replace('_', ' '), cost, picked) && !picked ? new SetTextureFormat(name, FormatChoices.Pick(game, family, current, start)) : null;
    }

    private static string Label(StoredFormat format) => format.Family.Replace('_', ' ') + (format.Srgb ? " sRGB" : "");

    private static void Note(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 260f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }
}
