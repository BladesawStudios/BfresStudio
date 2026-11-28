using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The grid that says which textures a material is wanted to take: a row for each type of sampler, and a column for none of it or for at least so many layers.</summary>
/// <remarks>
/// Only the types the game's materials have are listed, and a row has a cell only for a number of layers some material has. A lit cell is what is asked of the type; clicking it again lets the type go, and a row
/// with nothing lit asks nothing. The grid changes the <see cref="SamplerFilter"/> it is given and holds only what it read from the catalogue.
/// </remarks>
public sealed class SamplerMatrix
{
    private const float RowHeight = 22f, CellWidth = 28f, Inset = 10f;
    private const int MostLayers = 3;

    // A type the game has, the most layers of it one material has (capped at the last column) and whether some material has none of it.
    private readonly record struct Row(SamplerType Type, int Layers, bool CanLack);

    private readonly List<Row> _rows = [];

    public bool IsEmpty => _rows.Count == 0;

    // The height that shows every row and the title without scrolling.
    public float Height => (_rows.Count + 2) * RowHeight + 12f;

    public void Read(MaterialCatalogue catalogue)
    {
        _rows.Clear();
        foreach (SamplerType type in SamplerType.All)
        {
            int[] layers = [.. catalogue.SamplerSets.Select(type.LayersIn)];
            int most = Math.Min(MostLayers, layers.DefaultIfEmpty(0).Max());
            if (most > 0) _rows.Add(new Row(type, most, layers.Contains(0)));
        }
    }

    public void Draw(SamplerFilter filter)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float cells = width - Inset - CellWidth * (MostLayers + 1);
        Title(filter, width);
        Headings(cells);
        for (int i = 0; i < _rows.Count; i++) Line(filter, _rows[i], width, cells);
    }

    private static void Title(SamplerFilter filter, float width)
    {
        Vector2 at = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddText(at + new Vector2(Inset, (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(Theme.TextBright), "Textures");
        if (!filter.IsEmpty)
        {
            ImGui.SetCursorScreenPos(at + new Vector2(width - Flow.ButtonWidth("Clear") - Inset, 0));
            if (ImGui.SmallButton("Clear")) filter.Clear();
        }

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, RowHeight));
    }

    private static void Headings(float cells)
    {
        Vector2 at = ImGui.GetCursorScreenPos();
        for (int layers = 0; layers <= MostLayers; layers++)
        {
            string text = layers == 0 ? "no" : $"{layers}+";
            Vector2 centre = at + new Vector2(cells + CellWidth * (layers + 0.5f), RowHeight / 2f);
            ImGui.GetWindowDrawList().AddText(centre - ImGui.CalcTextSize(text) / 2f, ImGui.GetColorU32(Theme.TextDim), text);
        }

        ImGui.Dummy(new Vector2(0, RowHeight));
    }

    private static void Line(SamplerFilter filter, Row row, float width, float cells)
    {
        Vector2 at = ImGui.GetCursorScreenPos();
        int? wanted = filter.Wanted(row.Type);
        ImGui.PushID(row.Type.Name);
        ImGui.InvisibleButton("name", new Vector2(MathF.Max(1f, cells), RowHeight));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{row.Type.Name}: samplers {string.Join(", ", row.Type.Stems.Select(s => "_" + s))}");
        string name = Props.Elide(row.Type.Name, cells - Inset - 4f);
        ImGui.GetWindowDrawList().AddText(at + new Vector2(Inset, (RowHeight - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(wanted is null ? Theme.Text : Theme.TextBright), name);
        for (int layers = row.CanLack ? 0 : 1; layers <= row.Layers; layers++)
        {
            ImGui.SetCursorScreenPos(at + new Vector2(cells + CellWidth * layers, 0));
            if (Cell(layers, wanted == layers, row.Type.Name)) filter.Toggle(row.Type, layers);
        }

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, RowHeight));
        ImGui.PopID();
    }

    private static bool Cell(int layers, bool on, string type)
    {
        Vector2 min = ImGui.GetCursorScreenPos() + new Vector2(2f), max = min + new Vector2(CellWidth - 4f, RowHeight - 4f);
        bool clicked = ImGui.InvisibleButton($"cell{layers}", new Vector2(CellWidth, RowHeight));
        bool hot = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(on ? Theme.Accent : hot ? Theme.ButtonHover : Theme.Field), Theme.WidgetRounding);
        if (on) draw.AddCircleFilled((min + max) / 2f, 3f, ImGui.GetColorU32(Theme.TextBright));
        if (hot) ImGui.SetTooltip(layers == 0 ? $"Only materials with no {type} texture" : $"Only materials with at least {layers} {(layers == 1 ? "layer" : "layers")} of {type}");
        return clicked;
    }
}
