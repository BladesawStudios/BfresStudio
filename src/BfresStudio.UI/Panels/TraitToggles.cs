using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The rows under the texture grid that ask for what a material's render state does: translucent, additive or cutout.</summary>
/// <remarks>Only the traits some material of the game has are listed. A lit row is asked for, and a click lights or lets go of it; several lit rows must all be true of a material.</remarks>
internal sealed class TraitToggles
{
    private const float RowHeight = 22f, Inset = 10f;

    private static readonly (MaterialTraits Trait, string Name, string Tip)[] All =
    [
        (MaterialTraits.Translucent, "Translucent", "Blends over what is behind it (see-through glass, ghosts)"),
        (MaterialTraits.Additive, "Additive", "Adds its light to what is behind it (glows, fire)"),
        (MaterialTraits.Cutout, "Cutout", "Drops the pixels that fail an alpha test (leaves, hair, fences)"),
    ];

    private (MaterialTraits Trait, string Name, string Tip)[] _shown = [];

    public bool IsEmpty => _shown.Length == 0;

    public float Height => (_shown.Length + 1) * RowHeight + 12f;

    public void Read(MaterialCatalogue catalogue)
    {
        MaterialTraits present = catalogue.Present;
        _shown = [.. All.Where(a => present.HasFlag(a.Trait))];
    }

    public MaterialTraits Draw(MaterialTraits asked)
    {
        float width = ImGui.GetContentRegionAvail().X;
        Vector2 at = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddText(at + new Vector2(Inset, (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(Theme.TextBright), "Surface");
        ImGui.Dummy(new Vector2(width, RowHeight));
        foreach (var (trait, name, tip) in _shown)
            if (Row(name, tip, asked.HasFlag(trait), width)) asked ^= trait;
        return asked;
    }

    private static bool Row(string name, string tip, bool on, float width)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, RowHeight);
        bool clicked = ImGui.InvisibleButton(name, new Vector2(width, RowHeight));
        bool hot = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        if (on) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.8f }), Theme.ListRounding);
        else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.RowHover), Theme.ListRounding);
        draw.AddText(new Vector2(min.X + Inset, min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), name);
        if (hot) ImGui.SetTooltip(tip);
        return clicked;
    }
}
