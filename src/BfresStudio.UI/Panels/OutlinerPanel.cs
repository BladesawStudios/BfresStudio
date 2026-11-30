using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the left that lists what is open, like Blender's outliner: the archive, and under it each model's objects and skeleton, with a filter.</summary>
/// <remarks>
/// The archive opens to its models; each model opens to its Objects (the shapes, one click to select and highlight in the viewport, with the material shown in the Materials tab; clicking
/// again deselects) and its Skeleton (the bones in their hierarchy, with the local transform in a tooltip). Materials and textures live in the inspector, where they can be previewed.
/// A file with a single model leaves the model level out. Typing in the filter shows only the matching rows and the groups that hold them. With nothing open it offers to open a file.
/// </remarks>
public sealed class OutlinerPanel(StudioState state)
{
    private const float Indent = 14f;
    private const int OpenDepth = 1;

    private enum Glyph { Archive, Model, Group, Mesh, Bone }

    // Which rows are expanded; a row is opened by default the first time it is seen, so a collapse sticks.
    private readonly HashSet<string> _open = [], _seen = [];
    private string _filter = "";

    private bool Filtering => _filter.Length > 0;

    // The row being renamed and what is typed, and whether the click that just came through Row hit its eye.
    private string? _renaming;
    private string _renameText = "";
    private bool _renameFocus;
    private static bool _eyeHit;

    private void StartRename(string id, string current)
    {
        _renaming = id;
        _renameText = current;
        _renameFocus = true;
    }

    // Draws the text field in place of the row being renamed. Returns true while it is the one being renamed; newName is set on the frame the name is committed (Enter, or leaving the field after a change).
    private bool Renaming(string id, string current, int depth, out string? newName)
    {
        newName = null;
        if (_renaming != id) return false;
        float left = 4f + depth * Indent + 37f - 6f;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + left);
        ImGui.SetNextItemWidth(-6f);
        if (_renameFocus)
        {
            ImGui.SetKeyboardFocusHere();
            _renameFocus = false;
        }

        bool enter = ImGui.InputText("##rename", ref _renameText, 128, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        bool left2 = ImGui.IsItemDeactivated();
        if (ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _renaming = null;
            return true;
        }

        if (enter || left2)
        {
            string typed = _renameText.Trim();
            if (typed.Length > 0 && typed != current) newName = typed;
            _renaming = null;
        }

        return true;
    }

    public void Draw(Rect rect)
    {
        Area.Begin("Outliner", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Outliner");
        Area.EndHeader();

        Area.BeginBody("outliner body");
        if (state.Document is { } document) Tree(document);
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
        if (ImGui.Button("Open File...", new Vector2(width, 0))) state.RequestOpen();
        ImGui.Dummy(new Vector2(0, 2));
        Centered("or drop a file on the window", Theme.TextDim, width);
    }

    private static void Centered(string text, Vector4 color, float width)
    {
        string shown = Props.Elide(text, width);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0f, (width - ImGui.CalcTextSize(shown).X) / 2f));
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
    }

    private void Tree(ModelDocument document)
    {
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        ImGui.InputTextWithHint("##filter", "Filter", ref _filter, 64);
        ImGui.Dummy(new Vector2(0, 2));

        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0, 1));
        int shown = 0;
        Row(0, "archive", Glyph.Archive, document.Name, $"{document.Models.Count} {(document.Models.Count == 1 ? "model" : "models")}", Expandable("archive", true), false, document.Path, out bool toggled, eye: document.Models.Count == 0 ? -1 : ModelsEye(document, Enumerable.Range(0, document.Models.Count)));
        if (_eyeHit) HideModels(document, Enumerable.Range(0, document.Models.Count), ModelsEye(document, Enumerable.Range(0, document.Models.Count)) != 0);
        else if (toggled) Toggle("archive");
        if (PopupMenu.Begin("archive menu", 230f, context: true))
        {
            ImGui.BeginDisabled(document.Editor is null || document.Models.Count == 0);
            if (ImGui.MenuItem("Replace from glTF...")) state.ModelExchange.RequestImport();
            if (ImGui.MenuItem("Add from glTF...")) state.ModelExchange.RequestImport(true);
            ImGui.EndDisabled();
            ImGui.Separator();
            if (ImGui.MenuItem("Export Model...", null, false, document.Models.Count > 0)) state.ModelExchange.OpenExport();
            PopupMenu.End();
        }

        if (IsOpen("archive", true))
        {
            bool single = document.Models.Count == 1;
            for (int m = 0; m < document.Models.Count; m++)
            {
                ModelData model = document.Models[m];
                string key = "m" + m;
                int depth = 1;
                bool open = true;
                if (!single)
                {
                    Row(depth, key, Glyph.Model, model.Name, null, Expandable(key, true), false, null, out bool modelToggled, eye: ModelsEye(document, [m]));
                    if (_eyeHit) HideModels(document, [m], ModelsEye(document, [m]) != 0);
                    else if (modelToggled) Toggle(key);
                    open = IsOpen(key, true);
                    depth++;
                }

                if (open) shown += Sections(model, m, key, depth);
            }
        }

        ImGui.PopStyleVar();
        if (Filtering && shown == 0)
        {
            ImGui.Dummy(new Vector2(0, 6));
            GeneralPage.Dim("Nothing matches.");
        }
    }

    // The Objects and Skeleton groups of one model; returns how many leaf rows matched the filter.
    private int Sections(ModelData model, int m, string key, int depth)
    {
        int matched = 0;
        List<int> shapes = [.. Enumerable.Range(0, model.Shapes.Count).Where(s => Matches(model.Shapes[s].Name))];
        if (!Filtering || shapes.Count > 0)
        {
            string id = key + "/objects";
            int objectsEye = ShapesEye(m, Enumerable.Range(0, model.Shapes.Count));
            Row(depth, id, Glyph.Group, "Objects", Filtering ? $"{shapes.Count} of {model.Shapes.Count}" : model.Shapes.Count.ToString(), Expandable(id, true), false, null, out bool toggled, eye: model.Shapes.Count == 0 ? -1 : objectsEye);
            if (_eyeHit) state.SetShapesHidden(Enumerable.Range(0, model.Shapes.Count).Select(s => new ShapeSelection(m, s)), objectsEye != 0);
            else if (toggled) Toggle(id);
            if (IsOpen(id, true))
                foreach (int s in shapes)
                {
                    ShapeData shape = model.Shapes[s];
                    bool picked = state.SelectedShapes.Contains(new ShapeSelection(m, s));
                    bool empty = shape.Indices.Length == 0;
                    string tip = $"{shape.Name}\nMaterial: {(shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count ? model.Materials[shape.MaterialIndex].Name : "none")}\n{shape.Indices.Length / 3:N0} triangles, {shape.VertexCount:N0} vertices" + (empty ? "\nDraws nothing" : "");
                    bool shown = state.IsShapeShown(m, s);
                    string rowId = id + "/" + s;
                    if (Renaming(rowId, shape.Name, depth + 1, out string? newName))
                    {
                        if (newName is not null) state.Edit(new RenameShape(m, s, newName));
                    }
                    else
                    {
                        bool clicked = Row(depth + 1, rowId, Glyph.Mesh, shape.Name, empty ? "empty" : null, null, picked, tip, out _, dim: empty, selectable: true, eye: shown ? 1 : 0);
                        if (_eyeHit) state.SetShapesHidden([new ShapeSelection(m, s)], shown);
                        else if (clicked) state.SelectShape(picked && state.SelectedShapes.Count == 1 ? null : new ShapeSelection(m, s));
                        if (picked && state.SelectedShapes.Count == 1 && ImGui.IsKeyPressed(ImGuiKey.F2, false) && !ImGui.GetIO().WantTextInput) StartRename(rowId, shape.Name);
                        if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !_eyeHit) StartRename(rowId, shape.Name);
                    }

                    matched++;
                }
        }

        IReadOnlyList<BoneData> bones = model.Skeleton;
        if (bones.Count > 0)
        {
            bool[] show = ShownBones(bones);
            int count = show.Count(b => b);
            if (!Filtering || count > 0)
            {
                string id = key + "/skeleton";
                int skeletonEye = BonesEye(m, Enumerable.Range(0, bones.Count));
                Row(depth, id, Glyph.Bone, "Skeleton", Filtering ? $"{bones.Count(b => Matches(b.Name))} of {bones.Count}" : bones.Count.ToString(), Expandable(id, true), false, null, out bool toggled, eye: skeletonEye);
                if (_eyeHit) ToggleBonesEye(Enumerable.Range(0, bones.Count).Select(b => new BoneSelection(m, b)), skeletonEye != 0);
                else if (toggled) Toggle(id);
                if (IsOpen(id, true)) matched += Bones(m, bones, show, id, depth + 1);
            }
        }

        return matched;
    }

    // The bones in their hierarchy: each bone's children follow it one level deeper.
    private int Bones(int modelIndex, IReadOnlyList<BoneData> bones, bool[] show, string key, int depth)
    {
        List<int>[] children = new List<int>[bones.Count];
        List<int> roots = [];
        for (int i = 0; i < bones.Count; i++)
        {
            children[i] = [];
        }

        for (int i = 0; i < bones.Count; i++)
        {
            int parent = bones[i].Parent;
            if (parent >= 0 && parent < bones.Count && parent != i) children[parent].Add(i); else roots.Add(i);
        }

        int matched = 0;
        bool[] visited = new bool[bones.Count];
        void Walk(int i, int level)
        {
            int model = modelIndex;
            if (visited[i]) return;
            visited[i] = true;
            if (!show[i]) return;
            BoneData bone = bones[i];
            List<int> kids = [.. children[i].Where(c => show[c])];
            string id = key + "/" + i;
            bool parent = kids.Count > 0;
            bool picked = state.SelectedBone is { } sel && sel.Model == model && sel.Bone == i;
            if (Renaming(id, bone.Name, level, out string? newName))
            {
                if (newName is not null) state.Edit(new RenameBone(model, i, newName));
            }
            else
            {
                bool clicked = Row(level, id, Glyph.Bone, bone.Name, parent ? kids.Count.ToString() : null, parent ? Expandable(id, level - depth < OpenDepth) : null, picked, BoneTip(bone), out bool toggled, selectable: true, eye: BranchEye(model, bones, i));
                if (_eyeHit) ToggleBonesEye(ViewVisibility.Branch(bones, i).Select(b => new BoneSelection(model, b)), BranchEye(model, bones, i) != 0);
                else if (toggled) Toggle(id);
                else if (clicked) state.SelectBone(picked ? null : new BoneSelection(model, i));
                if (picked && ImGui.IsKeyPressed(ImGuiKey.F2, false) && !ImGui.GetIO().WantTextInput) StartRename(id, bone.Name);
                if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !_eyeHit && !toggled) StartRename(id, bone.Name);
            }

            if (Matches(bone.Name)) matched++;
            if (parent && IsOpen(id, level - depth < OpenDepth)) foreach (int c in kids) Walk(c, level + 1);
        }

        foreach (int root in roots) Walk(root, depth);
        return matched;
    }

    // The eye of a set of rows: 1 when everything in it is drawn, 0 when nothing is, 2 when some is.
    private static int Combine(IEnumerable<bool> shown)
    {
        bool any = false, all = true;
        foreach (bool one in shown)
        {
            any |= one;
            all &= one;
        }

        return all ? 1 : any ? 2 : 0;
    }

    private int ShapesEye(int model, IEnumerable<int> shapes) => Combine(shapes.Select(s => state.IsShapeShown(model, s)));

    private int BonesEye(int model, IEnumerable<int> bones) =>
        !state.Viewport.ShowSkeleton ? 0 : Combine(bones.Select(b => !state.ViewHiddenBones.Contains(new BoneSelection(model, b))));

    // A bone's eye follows its whole branch: closed when the skeleton or the bone itself is hidden, half when something below it is.
    private int BranchEye(int model, IReadOnlyList<BoneData> bones, int bone) =>
        !state.Viewport.ShowSkeleton || state.ViewHiddenBones.Contains(new BoneSelection(model, bone)) ? 0 : BonesEye(model, ViewVisibility.Branch(bones, bone)) == 1 ? 1 : 2;

    private void ToggleBonesEye(IEnumerable<BoneSelection> bones, bool hide)
    {
        if (!hide) state.Viewport.ShowSkeleton = true;
        state.SetBonesHidden(bones, hide);
    }

    // Models drawn: every shape and, when the skeleton overlay is on, every bone of them.
    private int ModelsEye(ModelDocument document, IEnumerable<int> models) =>
        Combine(models.SelectMany(m =>
        {
            int shapes = ShapesEye(m, Enumerable.Range(0, document.Models[m].Shapes.Count));
            return state.Viewport.ShowSkeleton
                ? new[] { shapes, BonesEye(m, Enumerable.Range(0, document.Models[m].Skeleton.Count)) }
                : [shapes];
        }).Select(e => e == 1));

    private void HideModels(ModelDocument document, IEnumerable<int> models, bool hide)
    {
        int[] chosen = [.. models];
        state.SetShapesHidden(chosen.SelectMany(m => Enumerable.Range(0, document.Models[m].Shapes.Count).Select(s => new ShapeSelection(m, s))), hide);
        state.SetBonesHidden(chosen.SelectMany(m => Enumerable.Range(0, document.Models[m].Skeleton.Count).Select(b => new BoneSelection(m, b))), hide);
    }

    private static string BoneTip(BoneData bone) =>
        $"{bone.Name}\nPosition  {bone.Position.X:0.###}  {bone.Position.Y:0.###}  {bone.Position.Z:0.###}\nRotation  {bone.RotationDegrees.X:0.#}  {bone.RotationDegrees.Y:0.#}  {bone.RotationDegrees.Z:0.#}\nScale  {bone.Scale.X:0.###}  {bone.Scale.Y:0.###}  {bone.Scale.Z:0.###}";

    // A bone is shown when it matches the filter or one of its descendants does; with no filter every bone is.
    private bool[] ShownBones(IReadOnlyList<BoneData> bones)
    {
        bool[] show = new bool[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            if (!Matches(bones[i].Name)) continue;
            // Walk up the parents, marking each; the guard stops a malformed file whose bones name each other.
            int at = i, guard = 0;
            while (at >= 0 && at < bones.Count && guard++ <= bones.Count)
            {
                if (show[at] && at != i) break;
                show[at] = true;
                int parent = bones[at].Parent;
                if (parent == at) break;
                at = parent;
            }
        }

        return show;
    }

    private bool Matches(string name) => !Filtering || name.Contains(_filter, StringComparison.OrdinalIgnoreCase);

    private bool? Expandable(string id, bool byDefault)
    {
        if (_seen.Add(id) && byDefault) _open.Add(id);
        return _open.Contains(id) || Filtering;
    }

    private bool IsOpen(string id, bool byDefault) => Expandable(id, byDefault) == true;

    private void Toggle(string id)
    {
        if (!_open.Remove(id)) _open.Add(id);
    }

    // One row of the tree, the full width of the area: the disclosure triangle (for a row that can open), a glyph, the name cut to fit, and a dim detail at the right. Returns whether it was clicked
    // (and, for a row that can open, <paramref name="toggled"/> says the click was on it); the tooltip is the full text.
    private static bool Row(int depth, string id, Glyph glyph, string label, string? detail, bool? open, bool selected, string? tip, out bool toggled, bool dim = false, bool selectable = false, int eye = -1)
    {
        _eyeHit = false;
        float height = Theme.RowHeight, width = ImGui.GetContentRegionAvail().X;
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, height);
        bool clicked = ImGui.InvisibleButton(id, new Vector2(width, height));
        bool hot = ImGui.IsItemHovered();
        Vector2 eyeAt = new(max.X - 14f, (min.Y + max.Y) / 2f);
        if (clicked && eye >= 0 && Vector2.Distance(ImGui.GetMousePos(), eyeAt) < 10f)
        {
            _eyeHit = true;
            clicked = false;
        }

        float arrowEdge = min.X + 4f + depth * Indent + 16f;
        toggled = clicked && open is not null && (!selectable || ImGui.GetMousePos().X < arrowEdge);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.75f }), Theme.WidgetRounding);
        else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), Theme.WidgetRounding);

        // Guide lines, one for each level above this row, so the nesting reads at a glance.
        for (int level = 1; level < depth; level++)
        {
            float x = min.X + 4f + level * Indent + 1f;
            draw.AddLine(new Vector2(x, min.Y), new Vector2(x, max.Y), ImGui.GetColorU32(Theme.Hex(0x303030)));
        }

        float left = min.X + 4f + depth * Indent, middle = (min.Y + max.Y) / 2f;
        uint text = ImGui.GetColorU32(selected ? Theme.TextBright : dim ? Theme.TextDim : Theme.Text), faint = ImGui.GetColorU32(Theme.TextDim);
        if (open is { } isOpen) Icons.Arrow(draw, new Vector2(left + 7f, middle), isOpen, hot || selected ? text : faint);
        Vector2 center = new(left + 23f, middle);
        uint icon = ImGui.GetColorU32(selected ? Theme.TextBright : GlyphColor(glyph, dim));
        switch (glyph)
        {
            case Glyph.Archive: Icons.Archive(draw, center, icon); break;
            case Glyph.Model: Icons.Cube(draw, center, icon); break;
            case Glyph.Group: Icons.Cube(draw, center, icon); break;
            case Glyph.Mesh: Icons.Mesh(draw, center, icon); break;
            default: Icons.Bone(draw, center, icon); break;
        }

        float textX = left + 37f, detailWidth = detail is null ? 0f : ImGui.CalcTextSize(detail).X, room = max.X - (eye >= 0 ? 26f : 8f) - detailWidth - (detail is null ? 0f : 8f) - textX;
        string shown = Props.Elide(label, room);
        float textY = middle - ImGui.GetTextLineHeight() / 2f;
        draw.AddText(new Vector2(textX, textY), text, shown);
        if (eye >= 0 && (hot || eye != 1 || selected)) Icons.Eye(draw, eyeAt, eye != 0, ImGui.GetColorU32(selected ? Theme.TextBright : eye == 0 ? Theme.TextDim : eye == 2 ? Theme.Text with { W = 0.45f } : Theme.Text with { W = 0.75f }));
        if (detail is not null) draw.AddText(new Vector2(max.X - (eye >= 0 ? 26f : 8f) - detailWidth, textY), selected ? ImGui.GetColorU32(Theme.TextBright with { W = 0.8f }) : faint, detail);
        if (hot && (tip is not null || shown != label)) ImGui.SetTooltip(tip ?? label);
        return clicked;
    }

    // Groups and the archive are tinted so the kinds of row tell apart: archive and model blue-grey, objects warm, bones cool.
    private static Vector4 GlyphColor(Glyph glyph, bool dim) => dim ? Theme.TextDim : glyph switch
    {
        Glyph.Archive => Theme.Hex(0x9bb7e0),
        Glyph.Model => Theme.Hex(0x9bb7e0),
        Glyph.Group => Theme.Hex(0xb8b8b8),
        Glyph.Mesh => Theme.Hex(0xe0a96a),
        _ => Theme.Hex(0x8fcf9a),
    };
}
