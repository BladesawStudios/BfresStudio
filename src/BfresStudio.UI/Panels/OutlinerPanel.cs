using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the left that lists what is open, like Blender's outliner: each model of the file with its shapes, one click to select.</summary>
/// <remarks>With nothing open it offers to open a file. Selecting a shape highlights it in the viewport and shows its material in the Materials tab; clicking it again deselects it.</remarks>
public sealed class OutlinerPanel(StudioState state)
{
    public void Draw(Rect rect)
    {
        Area.Begin("Outliner", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.PushFont(Fonts.Strong);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Outliner");
        ImGui.PopFont();
        Area.EndHeader();

        Area.BeginBody("outliner body");
        if (state.Document is { } document) Tree(document);
        else Empty();
        Area.EndBody();
        Area.End();
    }

    private void Empty()
    {
        GeneralPage.Dim("Nothing is open.");
        ImGui.Dummy(new Vector2(0, 4));
        if (ImGui.Button("Open File...", new Vector2(ImGui.GetContentRegionAvail().X, 0))) state.RequestOpen();
        ImGui.Dummy(new Vector2(0, 2));
        GeneralPage.Dim("or drop a .bfres here");
    }

    private void Tree(ModelDocument document)
    {
        ImGui.PushFont(Fonts.Strong);
        ImGui.TextUnformatted(document.Name);
        ImGui.PopFont();
        ImGui.Dummy(new Vector2(0, 2));
        for (int m = 0; m < document.Models.Count; m++)
        {
            ModelData model = document.Models[m];
            ImGui.PushID(m);
            ImGui.SetNextItemOpen(true, ImGuiCond.Once);
            if (ImGui.TreeNodeEx($"{model.Name} ({model.Shapes.Count})###model", ImGuiTreeNodeFlags.SpanAvailWidth))
            {
                ImGui.Indent(10f);
                for (int s = 0; s < model.Shapes.Count; s++)
                {
                    bool picked = state.Selected is { } sel && sel.Model == m && sel.Shape == s;
                    bool empty = model.Shapes[s].Indices.Length == 0;
                    if (empty) ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
                    if (ImGui.Selectable(model.Shapes[s].Name + "##shape" + s, picked)) state.SelectShape(picked ? null : new ShapeSelection(m, s));
                    if (empty) ImGui.PopStyleColor();
                }

                ImGui.Unindent(10f);
                ImGui.TreePop();
            }

            ImGui.PopID();
        }
    }
}
