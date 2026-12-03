using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Objects group of one model in the outliner: a row for each shape.</summary>
/// <remarks>A click selects a shape and highlights it in the viewport, with its material shown in the Materials tab; clicking again deselects. A shape can be renamed and hidden from its row.</remarks>
internal sealed class OutlinerObjects(StudioState state, OutlinerFolds folds, OutlinerRename rename, ViewEyes eyes)
{
    // Returns the match count; hidden at zero.
    public int Draw(ModelData model, int m, string key, int depth)
    {
        List<int> shapes = [.. Enumerable.Range(0, model.Shapes.Count).Where(s => folds.Matches(model.Shapes[s].Name))];
        if (folds.Filtering && shapes.Count == 0) return 0;
        string id = key + "/objects";
        int eye = eyes.Shapes(m, Enumerable.Range(0, model.Shapes.Count));
        OutlinerHit hit = OutlinerRow.Draw(depth, id, OutlinerGlyph.Group, "Objects", folds.Filtering ? $"{shapes.Count} of {model.Shapes.Count}" : model.Shapes.Count.ToString(), folds.IsOpen(id, true), false, null,
            eye: model.Shapes.Count == 0 ? -1 : eye);
        if (hit.Eye) state.Visibility.SetShapesHidden(Enumerable.Range(0, model.Shapes.Count).Select(s => new ShapeSelection(m, s)), eye != 0);
        else if (hit.Toggled) folds.Toggle(id);
        if (!folds.IsOpen(id, true)) return 0;
        foreach (int s in shapes) Shape(model, m, s, id + "/" + s, depth + 1);
        return shapes.Count;
    }

    private void Shape(ModelData model, int m, int s, string rowId, int depth)
    {
        ShapeData shape = model.Shapes[s];
        bool picked = state.Selection.Shapes.Contains(new ShapeSelection(m, s));
        bool empty = shape.Indices.Length == 0;
        string tip = $"{shape.Name}\nMaterial: {(shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count ? model.Materials[shape.MaterialIndex].Name : "none")}\n{shape.Indices.Length / 3:N0} triangles, {shape.VertexCount:N0} vertices" + (empty ? "\nDraws nothing" : "");
        bool shown = state.Visibility.IsShapeShown(m, s);
        if (rename.Draw(rowId, shape.Name, depth, out string? newName))
        {
            if (newName is not null) state.Edit(new RenameShape(m, s, newName));
            return;
        }

        OutlinerHit hit = OutlinerRow.Draw(depth, rowId, OutlinerGlyph.Mesh, shape.Name, empty ? "empty" : null, null, picked, tip, dim: empty, selectable: true, eye: shown ? 1 : 0);
        if (hit.Eye) state.Visibility.SetShapesHidden([new ShapeSelection(m, s)], shown);
        else if (hit.Clicked) state.Selection.SelectShape(picked && state.Selection.Shapes.Count == 1 ? null : new ShapeSelection(m, s));
        rename.Offer(rowId, shape.Name, picked && state.Selection.Shapes.Count == 1, hit.Eye);
        if (PopupMenu.Begin("object menu " + rowId, 230f, context: true))
        {
            // The whole selection when this object is in it.
            int[] these = picked ? [.. state.Selection.Shapes.Where(x => x.Model == m).Select(x => x.Shape)] : [s];
            if (ImGui.MenuItem(these.Length == 1 ? "Replace from glTF..." : $"Replace {these.Length} Objects from glTF...", null, false, state.Document?.Editor is not null))
                state.ModelExchange.RequestReplaceObjects(new ObjectTargets(m, these));
            PopupMenu.End();
        }
    }
}
