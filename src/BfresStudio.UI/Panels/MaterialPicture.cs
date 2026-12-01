using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The picture the game's renderer draws of the picked material, on the model it comes from or on the object it is meant for.</summary>
/// <remarks>The picture is made in the background, so moving through the list never waits, and its room is kept while it is made. A switch under it picks which of the two is shown, and keeps that pick.</remarks>
internal sealed class MaterialPicture(StudioState state, FrameImage images, MaterialDestination destination)
{
    private bool _onTarget;

    public void Draw(ModelDocument document, MaterialPlacement placement, MaterialCatalogue catalogue, MaterialEntry entry, float width)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, width * 0.75f);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x1b1b1b)), 6f);
        ShadedFrame? frame = null;
        string note = "";
        if (state.Shaded is { } shaded && state.CatalogueRomfs is { } romfs)
        {
            string file = Path.Combine(romfs, catalogue.FileOf(entry));
            frame = shaded.CataloguePreview(_onTarget && placement.Shapes.Count > 0 ? destination.OnModel(document, catalogue, entry, file) : new($"model|{file}|{entry.Key}", file, entry.Name));
            note = shaded.CatalogueNote;
        }

        if (frame is not null)
        {
            // The picture is square and the box is not: it is shown as large as fits, in the middle.
            float side = Math.Min(max.X - min.X, max.Y - min.Y);
            Vector2 centre = (min + max) / 2f;
            draw.AddImageRounded((IntPtr)images.Get(frame), centre - new Vector2(side) / 2f, centre + new Vector2(side) / 2f, Vector2.Zero, Vector2.One, 0xFFFFFFFF, 6f);
        }
        else Waiting(note, min, width);

        ImGui.SetCursorScreenPos(new Vector2(min.X, max.Y + 6f));
        // With no object to draw it on there is only the original, and nothing to switch.
        if (placement.Shapes.Count > 0) Switches(placement, width);
    }

    private static void Waiting(string note, Vector2 min, float width)
    {
        ImGui.SetCursorScreenPos(min + new Vector2(12f, 12f));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 24f);
        ImGui.TextUnformatted(note.Length > 0 ? note : "Preparing the preview...");
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }

    private void Switches(MaterialPlacement placement, float width)
    {
        float half = (width - 6f) / 2f;
        string onShape = placement.Shapes.Count == 1 ? placement.Shapes[0].Name : "your model";
        if (Switch("Original", !_onTarget, half, "The material on the model it comes from.")) _onTarget = false;
        ImGui.SameLine(0f, 6f);
        if (Switch(Props.Elide(onShape, half - 20f), _onTarget, half, $"The material put on {onShape}: a copy of your model is drawn, so nothing in it changes.")) _onTarget = true;
    }

    // One of two side by side buttons, lit when it is the one that is on.
    private static bool Switch(string label, bool on, float width, string tip)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, on ? Theme.Accent : Theme.Button);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, on ? Theme.AccentHover : Theme.ButtonHover);
        bool clicked = ImGui.Button($"{label}##switch{width}", new Vector2(width, 24f));
        ImGui.PopStyleColor(2);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
        return clicked;
    }
}
