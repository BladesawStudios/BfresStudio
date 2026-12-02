using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Asks for materials by any shader option: pick the option, then the value it is set to, and it is held until it is clicked off.</summary>
/// <remarks>Options and values are those the game's kinds have, each value with how many materials set it. The held ones are listed under the pickers, and several must all hold.</remarks>
internal sealed class OptionPicker
{
    private const float RowHeight = 22f, Inset = 10f;

    private Dictionary<string, SortedDictionary<string, int>> _values = [];
    private string[] _names = [];
    private string _name = "", _search = "";

    public bool IsEmpty => _names.Length == 0;

    public float Height(OptionFilter filter) => (filter.Held.Count + 3) * RowHeight + 16f;

    public void Read(MaterialCatalogue catalogue)
    {
        _values = [];
        foreach (MaterialKind kind in catalogue.Kinds)
            foreach (var (name, value) in kind.Options)
            {
                if (!_values.TryGetValue(name, out var values)) _values[name] = values = [];
                values[value] = values.GetValueOrDefault(value) + kind.Uses;
            }

        _names = [.. _values.Keys.Order(StringComparer.Ordinal)];
        _name = "";
    }

    public void Draw(OptionFilter filter)
    {
        float width = ImGui.GetContentRegionAvail().X;
        Vector2 at = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddText(at + new Vector2(Inset, (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(Theme.TextBright), "Shader option");
        ImGui.Dummy(new Vector2(width, RowHeight));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Inset);
        ImGui.SetNextItemWidth(width - Inset * 2f);
        Names();
        if (_values.TryGetValue(_name, out var values))
        {
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Inset);
            ImGui.SetNextItemWidth(width - Inset * 2f);
            Values(filter, values);
        }

        Held(filter, width);
    }

    private void Names()
    {
        if (!ImGui.BeginCombo("##optionName", _name.Length == 0 ? "Option..." : _name)) return;
        ImGui.SetNextItemWidth(-1f);
        ImGui.InputTextWithHint("##optionSearch", "Search", ref _search, 64);
        foreach (string name in _names)
            if ((_search.Length == 0 || name.Contains(_search, StringComparison.OrdinalIgnoreCase)) && ImGui.Selectable(name, name == _name)) _name = name;
        ImGui.EndCombo();
    }

    private void Values(OptionFilter filter, SortedDictionary<string, int> values)
    {
        if (!ImGui.BeginCombo("##optionValue", "Value...")) return;
        foreach (var (value, uses) in values)
            if (ImGui.Selectable($"{OptionGlossary.Described(_name, value)}   ({uses:N0})")) filter.Set(_name, value);
        ImGui.EndCombo();
    }

    private static void Held(OptionFilter filter, float width)
    {
        foreach (var (name, value) in filter.Held.ToArray())
        {
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, RowHeight);
            bool clicked = ImGui.InvisibleButton(name, new Vector2(width, RowHeight));
            ImDrawListPtr draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = ImGui.IsItemHovered() ? 0.6f : 0.8f }), Theme.ListRounding);
            draw.AddText(new Vector2(min.X + Inset, min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(Theme.TextBright), Props.Elide($"{name} = {OptionGlossary.Described(name, value)}", width - Inset * 2f - 16f));
            draw.AddText(new Vector2(max.X - Inset - 6f, min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(Theme.TextBright), "x");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Click to let go");
            if (clicked) filter.Remove(name);
        }
    }
}
