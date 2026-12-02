using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The left column of the Add Material window: the textures a material is wanted to take, and under them the models the listed materials are in.</summary>
/// <remarks>
/// The textures are a <see cref="SamplerMatrix"/>, as tall as its rows up to most of the column, under it <see cref="TraitToggles"/> ask for what the render state does, and <see cref="OptionPicker"/> for any shader option. Each model is a row with how many materials are left under it; a click narrows the list to it and a second
/// click lets go.
/// </remarks>
internal sealed class MaterialFacets(MaterialListing listing)
{
    private const float FacetRow = 22f;

    private readonly SamplerMatrix _matrix = new();
    private readonly TraitToggles _traits = new();
    private readonly OptionPicker _options = new();

    public void Read(MaterialCatalogue catalogue)
    {
        _matrix.Read(catalogue);
        _traits.Read(catalogue);
        _options.Read(catalogue);
    }

    public void Draw()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        if (!_matrix.IsEmpty)
        {
            ImGui.BeginChild("textureFacets", new Vector2(0, MathF.Min(_matrix.Height, ImGui.GetContentRegionAvail().Y * 0.65f)), ImGuiChildFlags.None);
            ImGui.Dummy(new Vector2(0, 4));
            _matrix.Draw(listing.Textures);
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 8));
        }

        if (!_traits.IsEmpty)
        {
            ImGui.BeginChild("traitFacets", new Vector2(0, _traits.Height), ImGuiChildFlags.None);
            ImGui.Dummy(new Vector2(0, 4));
            listing.Traits = _traits.Draw(listing.Traits);
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 8));
        }

        if (!_options.IsEmpty)
        {
            ImGui.BeginChild("optionFacets", new Vector2(0, MathF.Min(_options.Height(listing.Options), ImGui.GetContentRegionAvail().Y * 0.5f)), ImGuiChildFlags.None);
            ImGui.Dummy(new Vector2(0, 4));
            _options.Draw(listing.Options);
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 8));
        }

        ImGui.BeginChild("modelFacets", new Vector2(0, 0), ImGuiChildFlags.None);
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.SetCursorPosX(10f);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
        ImGui.TextUnformatted("Model");
        ImGui.PopStyleColor();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted($"  {listing.Models.Count:N0}");
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4));
        listing.Model = FacetList(listing.Models, listing.Model);
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    private static string? FacetList(IReadOnlyList<(string Name, int Count)> facets, string? current)
    {
        string? result = current;
        float width = ImGui.GetContentRegionAvail().X;
        (int first, int last, float start) = VirtualRows.Begin(facets.Count, FacetRow);
        for (int i = first; i < last; i++)
        {
            (string name, int count) = facets[i];
            bool on = name == current;
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, FacetRow);
            bool clicked = ImGui.InvisibleButton($"mo{i}", new Vector2(width, FacetRow));
            bool hot = ImGui.IsItemHovered();
            ImDrawListPtr draw = ImGui.GetWindowDrawList();
            if (on) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.8f }), Theme.ListRounding);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.RowHover), Theme.ListRounding);
            string number = count.ToString("N0");
            float numberWidth = ImGui.CalcTextSize(number).X, y = min.Y + (FacetRow - ImGui.GetTextLineHeight()) / 2f;
            draw.AddText(new Vector2(max.X - 10f - numberWidth, y), ImGui.GetColorU32(on ? Theme.TextBright : Theme.TextDim), number);
            draw.AddText(new Vector2(min.X + 10f, y), ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), Props.Elide(name, width - numberWidth - 32f));
            if (clicked) result = on ? null : name;
        }

        VirtualRows.End(facets.Count, FacetRow, start);
        return result;
    }
}
