using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the left that lists what is open, like Blender's outliner: the archive, and under it each model's objects and skeleton, with a filter.</summary>
/// <remarks>
/// The archive opens to its models; each model opens to its Objects (<see cref="OutlinerObjects"/>) and its Skeleton (<see cref="OutlinerSkeleton"/>). Materials and textures live in the inspector, where they
/// can be previewed. A file with a single model leaves the model level out. Typing in the filter shows only the matching rows and the groups that hold them. With nothing open it offers to open a file.
/// </remarks>
public sealed class OutlinerPanel
{
    private readonly StudioState _state;
    private readonly OutlinerFolds _folds = new();
    private readonly ViewEyes _eyes;
    private readonly OutlinerObjects _objects;
    private readonly OutlinerSkeleton _skeleton;

    public OutlinerPanel(StudioState state)
    {
        _state = state;
        _eyes = new ViewEyes(state);
        OutlinerRename rename = new();
        _objects = new OutlinerObjects(state, _folds, rename, _eyes);
        _skeleton = new OutlinerSkeleton(state, _folds, rename, _eyes);
    }

    public void Draw(Rect rect)
    {
        Area.Begin("Outliner", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Outliner");
        Area.EndHeader();

        Area.BeginBody("outliner body");
        if (_state.Document is { } document) Tree(document);
        else Empty();
        Area.EndBody();
        Area.End();
    }

    private void Empty()
    {
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.Dummy(new Vector2(0, 14));
        Centered("Nothing is open", Theme.Text, width);
        Centered("Open a .bfres model to see its", Theme.TextDim, width);
        Centered("objects and skeleton here.", Theme.TextDim, width);
        ImGui.Dummy(new Vector2(0, 8));
        if (ImGui.Button("Open File...", new Vector2(width, 0))) _state.RequestOpen();
        ImGui.Dummy(new Vector2(0, 2));
        Centered("or drop a file on the window", Theme.TextDim, width);
    }

    private static void Centered(string text, Vector4 color, float width) => CenteredText.Draw(text, color, ImGui.GetCursorPosX(), width, width);

    private void Tree(ModelDocument document)
    {
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        ImGui.InputTextWithHint("##filter", "Filter", ref _folds.Filter, 64);
        ImGui.Dummy(new Vector2(0, 2));

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0, 1));
        int shown = 0;
        Archive(document);
        if (_folds.IsOpen("archive", true))
        {
            bool single = document.Models.Count == 1;
            for (int m = 0; m < document.Models.Count; m++)
            {
                ModelData model = document.Models[m];
                string key = "m" + m;
                bool open = single || Model(document, m, key);
                int depth = single ? 1 : 2;
                if (open) shown += _objects.Draw(model, m, key, depth) + _skeleton.Draw(model, m, key, depth);
            }
        }

        ImGui.PopStyleVar();
        if (_folds.Filtering && shown == 0)
        {
            ImGui.Dummy(new Vector2(0, 6));
            GeneralPage.Dim("Nothing matches.");
        }
    }

    private void Archive(ModelDocument document)
    {
        IEnumerable<int> all = Enumerable.Range(0, document.Models.Count);
        OutlinerHit hit = OutlinerRow.Draw(0, "archive", OutlinerGlyph.Archive, document.Name, $"{document.Models.Count} {(document.Models.Count == 1 ? "model" : "models")}", _folds.IsOpen("archive", true), false, document.Path,
            eye: document.Models.Count == 0 ? -1 : _eyes.Models(document, all));
        if (hit.Eye) _eyes.SetModels(document, all, _eyes.Models(document, all) != 0);
        else if (hit.Toggled) _folds.Toggle("archive");
        if (PopupMenu.Begin("archive menu", 230f, context: true))
        {
            ImGui.BeginDisabled(document.Editor is null || document.Models.Count == 0);
            if (ImGui.MenuItem("Replace from glTF...")) _state.ModelExchange.RequestImport();
            if (ImGui.MenuItem("Add from glTF...")) _state.ModelExchange.RequestImport(true);
            ImGui.EndDisabled();
            ImGui.Separator();
            if (ImGui.MenuItem("Export Model...", null, false, document.Models.Count > 0)) _state.ModelExchange.OpenExport();
            PopupMenu.End();
        }
    }

    // The row of one model of a file that holds several; true while it is open.
    private bool Model(ModelDocument document, int m, string key)
    {
        OutlinerHit hit = OutlinerRow.Draw(1, key, OutlinerGlyph.Model, document.Models[m].Name, null, _folds.IsOpen(key, true), false, null, eye: _eyes.Models(document, [m]));
        if (hit.Eye) _eyes.SetModels(document, [m], _eyes.Models(document, [m]) != 0);
        else if (hit.Toggled) _folds.Toggle(key);
        return _folds.IsOpen(key, true);
    }
}
