using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The middle column of the Add Material window: the listed materials, each with the model it is in.</summary>
/// <remarks>
/// The materials the objects cannot be drawn with are dimmed. A click picks one and a double click adds it at once. The whole list is kept and only the rows in view are drawn; an empty list says what might
/// show more. <see cref="Centered"/> writes a line of the window's columns in the middle of one.
/// </remarks>
internal sealed class MaterialList(StudioState state, MaterialListing listing, MaterialDestination destination, Action<ModelDocument, MaterialCatalogue> place)
{
    private const float RowHeight = 24f;

    public static void Centered(string text, Vector4 color, float width) => CenteredText.Draw(text, color, 0f, width, Math.Max(40f, width - 40f));

    public void Draw(ModelDocument document, MaterialCatalogue catalogue)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float nameWidth = Math.Max(180f, width * 0.5f);
        Columns(width, nameWidth);
        ImGui.BeginChild("rows", new Vector2(0, 0), ImGuiChildFlags.None);
        if (listing.Matches.Count == 0) Nothing();
        width = ImGui.GetContentRegionAvail().X;
        (int first, int last, float start) = VirtualRows.Begin(listing.Matches.Count, RowHeight);
        for (int i = first; i < last; i++) Row(document, catalogue, i, width, nameWidth);
        VirtualRows.End(listing.Matches.Count, RowHeight, start);
        ImGui.EndChild();
    }

    private static void Columns(float width, float nameWidth)
    {
        ImDrawListPtr head = ImGui.GetWindowDrawList();
        Vector2 at = ImGui.GetCursorScreenPos();
        uint dim = ImGui.GetColorU32(Theme.TextDim);
        head.AddText(at + new Vector2(10f, 3f), dim, "material");
        head.AddText(at + new Vector2(10f + nameWidth, 3f), dim, "model");
        ImGui.Dummy(new Vector2(width, 22f));
        head.AddLine(new Vector2(at.X, at.Y + 21f), new Vector2(at.X + width, at.Y + 21f), ImGui.GetColorU32(Theme.Separator));
    }

    private void Nothing()
    {
        ImGui.Dummy(new Vector2(0, 40));
        Centered("No material matches.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
        if (!listing.Textures.IsEmpty)
        {
            ImGui.Dummy(new Vector2(0, 4));
            Centered("Clear some of the textures asked for to see more.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
        }

        if (listing.OnlyCompatible && state.Selection.Shapes.Count > 0)
        {
            ImGui.Dummy(new Vector2(0, 4));
            Centered("Turn off Only compatible to see the ones the selection cannot draw.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
        }
    }

    private void Row(ModelDocument document, MaterialCatalogue catalogue, int i, float width, float nameWidth)
    {
        MaterialMatch match = listing.Matches[i];
        MaterialEntry entry = catalogue.Entries[match.Entry];
        bool selected = listing.Picked == match.Entry;
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, RowHeight);
        bool clicked = ImGui.InvisibleButton($"##e{match.Entry}", new Vector2(width, RowHeight));
        bool hot = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.85f }), Theme.ListRounding);
        else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), Theme.ListRounding);
        else if (i % 2 == 1) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x272727)), Theme.ListRounding);
        float y = min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f;
        uint text = ImGui.GetColorU32(selected ? Theme.TextBright : match.Compatible ? Theme.Text : Theme.TextDim with { W = 0.6f });
        draw.AddText(new Vector2(min.X + 10f, y), text, Props.Elide(entry.Name, nameWidth - 12f));
        draw.AddText(new Vector2(min.X + 10f + nameWidth, y), ImGui.GetColorU32(selected ? Theme.TextBright : Theme.TextDim), Props.Elide(catalogue.ModelOf(entry), width - nameWidth - 20f));
        if (clicked)
        {
            if (listing.Picked != match.Entry) destination.Browse(document);
            listing.Picked = match.Entry;
        }

        // A double click adds at once; a replacement is only made by the button under the question.
        if (hot && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !destination.Placement(document).Replaces) place(document, catalogue);
    }
}
