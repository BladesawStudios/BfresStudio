using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The submenu of a texture's menu that picks what the shader reads from it: a mapping the games use, or each of red, green, blue and alpha by hand.</summary>
/// <remarks>Only mappings the format has the channels for are listed. Picking one packs the texture again, so that it keeps its look in game where the mapping can hold it.</remarks>
public static class TextureChannelMenu
{
    private static readonly (string Swizzle, string Use)[] Presets =
    [
        ("RGBA", "colour and alpha"), ("RGB1", "colour"), ("RRR1", "grey"), ("RRRG", "grey and alpha"),
        ("RG01", "normal map"), ("RA01", "normal map in red and alpha"), ("RRRR", "mask"),
    ];

    private static readonly string[] Outputs = ["Red", "Green", "Blue", "Alpha"];

    public static ModelEdit? Draw(string name, string family, string swizzle)
    {
        if (!ImGui.BeginMenu($"Channels ({swizzle})###channels")) return null;
        ModelEdit? edit = null;
        foreach ((string preset, string use) in Presets)
        {
            // BC1's one bit of alpha is no place for a normal map's Y.
            if (!FormatChoices.Fits(family, preset) || (family == "BC1" && preset == "RA01")) continue;
            bool picked = preset == swizzle;
            if (ImGui.MenuItem(preset, use, picked) && !picked) edit = new SetTextureChannels(name, preset);
        }

        ImGui.Separator();
        for (int i = 0; i < Outputs.Length; i++) edit = Custom(name, family, swizzle, i) ?? edit;
        ImGui.EndMenu();
        return edit;
    }

    private static ModelEdit? Custom(string name, string family, string swizzle, int output)
    {
        ModelEdit? edit = null;
        ImGui.SetNextItemWidth(Theme.ChannelPickerWidth);
        if (!ImGui.BeginCombo(Outputs[output], swizzle[output].ToString())) return null;
        foreach (char source in "RGBA01")
        {
            if (!FormatChoices.Fits(family, source.ToString())) continue;
            bool picked = source == swizzle[output];
            if (ImGui.Selectable(source.ToString(), picked) && !picked) edit = new SetTextureChannels(name, $"{swizzle[..output]}{source}{swizzle[(output + 1)..]}");
        }

        ImGui.EndCombo();
        return edit;
    }
}
