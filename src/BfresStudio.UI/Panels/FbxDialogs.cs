using System.Numerics;
using BfresStudio.Fbx;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The two FBX windows: the import window, where the objects of a picked file are seen next to the model they would join or replace, chosen, given materials and bound to the model, and the export window, where the user says what goes into the file.</summary>
/// <remarks>
/// <para>
/// The import window shows two pictures with one camera: the open model as it is, and the model as it would be after the import (the chosen meshes added to it, or alone on the file's skeleton when replacing), each shape
/// drawn in the colour of the material it was given, or with the model's own textures. Dragging either picture turns both. The file is read again whenever a setting that changes how it is read (turn, scale, flipped V) changes.
/// Nothing touches the model until Import, which is one edit, so one undo takes all the objects back.
/// </para>
/// </remarks>
public sealed class FbxDialogs(StudioState state, ViewportRenderer renderer) : IDisposable
{
    private const string ImportTitle = "Import FBX", ExportTitle = "Export FBX";
    private static readonly string[] Turns = ["Not turned", "Turn +90 degrees about X", "Turn -90 degrees about X", "Turn 180 degrees about X"];
    private static readonly string[] Looks = ["Material colours", "Textured", "Clay"];

    private FbxSource? _source;
    private ImportedModel? _imported;
    private string? _error;
    private int _turn;
    private float _scale = 1f;
    private bool _flipV = true, _leaves = true, _useSkeleton = true, _replace, _removeObjects, _opened, _exportSkeleton = true, _exportTextures = true, _exportOpened, _showBones = true;
    private int _rigidBone, _look;
    private (int Turn, float Scale, bool Flip, bool Leaves) _readWith;
    private bool[] _include = [];
    private int[] _material = [];

    private PreviewPanel? _before, _after;
    private readonly OrbitCamera _camera = new();
    private string _loadedKey = "";
    private bool _reframe = true;
    private ModelDocument? _beforeLoaded;

    public void Dispose()
    {
        _before?.Dispose();
        _after?.Dispose();
    }

    public void Draw(Vector2 window)
    {
        DrawImport(window);
        DrawExport(window);
    }

    private void DrawExport(Vector2 window)
    {
        if (state.FbxExportOpen && !_exportOpened)
        {
            ImGui.OpenPopup(ExportTitle);
            _exportOpened = true;
        }

        if (!state.FbxExportOpen) _exportOpened = false;
        ImGui.SetNextWindowPos(window / 2f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(460f, window.X - 40f), 0f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        if (ImGui.BeginPopupModal(ExportTitle, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            ImGui.TextWrapped("Writes the model's objects as an FBX: Y up, in metres, the way the game has them.");
            ImGui.Dummy(new Vector2(0, 4));
            bool hasBones = state.Document is { Models.Count: > 0 } d && d.Models[0].Skeleton.Count > 0;
            ImGui.BeginDisabled(!hasBones);
            ImGui.Checkbox("With skeleton and skin weights", ref _exportSkeleton);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(hasBones ? "Bones as limb nodes, and each object skinned to the bones that pull on it. Without it the objects are plain meshes in the bind pose." : "This model has no skeleton.");
            ImGui.Checkbox("With pictures of the colour textures", ref _exportTextures);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("PNG files of each material's colour texture, in a folder next to the FBX, named by the materials.");
            ImGui.Dummy(new Vector2(0, 8));
            if (ImGui.Button("Export...", new Vector2(110, 0)))
            {
                state.FbxExportOpen = false;
                ImGui.CloseCurrentPopup();
                state.RequestExportFbx(_exportSkeleton && hasBones, _exportTextures);
            }

            ImGui.SameLine();
            if (ImGui.Button("Cancel", new Vector2(110, 0)))
            {
                state.FbxExportOpen = false;
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
        else if (!ImGui.IsPopupOpen(ExportTitle)) state.FbxExportOpen = false;

        ImGui.PopStyleVar();
    }

    private void DrawImport(Vector2 window)
    {
        if (state.FbxToImport is null)
        {
            _opened = false;
            return;
        }

        if (!ReferenceEquals(_source, state.FbxToImport))
        {
            _source = state.FbxToImport;
            _readWith = default;
            _imported = null;
            _turn = 0;
            _scale = 1f;
            _flipV = true;
            _rigidBone = 0;
            _useSkeleton = true;
            _replace = false;
            _removeObjects = !state.FbxAddMode;
            _loadedKey = "";
            _reframe = true;
            _beforeLoaded = null;
            _include = [];
            _material = [];
        }

        if (!_opened)
        {
            ImGui.OpenPopup(ImportTitle);
            _opened = true;
        }

        if (state.Document is not { Models.Count: > 0 } document)
        {
            state.FbxToImport = null;
            return;
        }

        ModelData model = document.Models[0];
        ImGui.SetNextWindowPos(window / 2f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(1040f, window.X - 30f), MathF.Min(820f, window.Y - 30f)));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        bool open = true;
        if (ImGui.BeginPopupModal(ImportTitle, ref open, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            Read(document);
            GeneralPage.Dim(_source!.Path);
            Settings();
            if (_error is not null) ImGui.TextColored(new Vector4(1f, 0.5f, 0.4f, 1f), _error);
            else if (_imported is not null)
            {
                Options(model);
                Previews(document);
                Meshes(model);
            }

            Footer(document, model);
            ImGui.EndPopup();
        }
        else if (!open || !ImGui.IsPopupOpen(ImportTitle)) state.FbxToImport = null;

        ImGui.PopStyleVar();
    }

    private void Read(ModelDocument document)
    {
        (int, float, bool, bool) now = (_turn, _scale, _flipV, _leaves);
        if (_imported is not null && now == _readWith) return;
        _readWith = now;
        try
        {
            _imported = FbxImport.Read(_source!.Bytes, _source.Name, new ModelImportOptions(ScaleMultiplier: _scale, RotateXDegrees: _turn switch { 1 => 90f, 2 => -90f, 3 => 180f, _ => 0f }, FlipV: _flipV, RemoveLeafBones: _leaves));
            _error = null;
            if (_include.Length != _imported.Meshes.Count)
            {
                _include = [.. _imported.Meshes.Select(m => m.Indices.Length >= 3)];
                _material = FbxImport.GuessMaterials(document.Models[0], _imported);
            }

            if (_imported.Bones.Count == 0) _useSkeleton = _replace = false;
            _loadedKey = "";
            _reframe = true;
        }
        catch (InvalidDataException e)
        {
            _imported = null;
            _error = e.Message;
        }
    }

    private void Settings()
    {
        ImGui.SetNextItemWidth(Flow.Fit(220));
        ImGui.Combo("Turn", ref _turn, Turns, Turns.Length);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Flow.Fit(110));
        ImGui.InputFloat("Scale", ref _scale, 0f, 0f, "%.4g");
        if (_scale <= 0f) _scale = 1f;
        ImGui.SameLine();
        ImGui.Checkbox("Flip V", ref _flipV);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("FBX measures the texture's V from the bottom and the game from the top; leave this on unless the pictures come out upside down.");
        ImGui.SameLine();
        ImGui.Checkbox("Drop leaf bones", ref _leaves);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Exporters add an end bone to each chain (named ..._end); this leaves them out. The file's own units are converted by itself, so no export setting is needed.");
        ImGui.Separator();
    }

    // What the import does to the model, and the file's notes.
    private void Options(ModelData model)
    {
        ImportedModel imported = _imported!;
        bool wasReplace = _replace, wasRemove = _removeObjects;
        ImGui.BeginDisabled(_replace);
        bool removeShown = _replace || _removeObjects;
        if (ImGui.Checkbox("Replace objects", ref removeShown)) _removeObjects = removeShown;
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Deletes the model's objects first, so the file's meshes take their place. Off, the meshes are added to what is there. Replacing the skeleton always replaces the objects too. One undo brings everything back.");
        ImGui.SameLine();
        ImGui.BeginDisabled(imported.Bones.Count == 0);
        ImGui.Checkbox("Replace skeleton", ref _replace);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(imported.Bones.Count == 0 ? "The file has no bones." : "Makes the file's bones the model's skeleton and skins the chosen meshes to them. Animations and attachments that name the old bones will not match. One undo brings the old skeleton back.");
        if (_replace != wasReplace || _removeObjects != wasRemove) { _loadedKey = ""; _reframe = true; }
        bool hasBones = imported.Bones.Count > 0 && model.Skeleton.Count > 0 && !_replace;
        ImGui.SameLine();
        ImGui.BeginDisabled(!hasBones);
        ImGui.Checkbox("Bind to this model's skeleton", ref _useSkeleton);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Skinned meshes get the weights of the bones of this model that have the same names. Off, every mesh rides one bone, as it was exported.");
        bool skin = _replace || (_useSkeleton && hasBones);
        if (_replace) ImGui.TextColored(new Vector4(1f, 0.8f, 0.4f, 1f), $"The model's {model.Shapes.Count} object(s) and {model.Skeleton.Count} bone(s) will be replaced by the file's {imported.Bones.Count} bone(s).");
        else if (!skin)
        {
            ImGui.SetNextItemWidth(Flow.Fit(260));
            string[] bones = [.. model.Skeleton.Select(b => b.Name)];
            _rigidBone = Math.Clamp(_rigidBone, 0, Math.Max(bones.Length - 1, 0));
            ImGui.Combo("Meshes ride bone", ref _rigidBone, bones, bones.Length);
        }
        else if (FbxImport.UnmatchedBones(model, imported) is { Count: > 0 } missing)
        {
            ImGui.TextColored(new Vector4(1f, 0.8f, 0.4f, 1f), $"{missing.Count} bone(s) of the file are not in this model and give no weight: {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? ", ..." : "")}");
        }

        GeneralPage.Dim(string.Join("  ", imported.Notes.TakeLast(2)));
    }

    // Two pictures with one camera: the model now and the model after.
    private void Previews(ModelDocument document)
    {
        ImportedModel imported = _imported!;
        _before ??= renderer.NewPreviewPanel();
        _after ??= renderer.NewPreviewPanel();
        int[] meshes = [.. Enumerable.Range(0, imported.Meshes.Count).Where(i => _include[i])];
        string key = $"{_look == 1}|{_replace}|{_removeObjects}|{string.Join(',', meshes)}|{string.Join(',', meshes.Select(i => _material[i]))}|{_readWith}";
        ModelDocument after = default!;
        if (key != _loadedKey)
        {
            _loadedKey = key;
            after = FbxImport.Preview(document, imported, meshes, [.. meshes.Select(i => _material[i])], _replace, _look == 1, _removeObjects);
            _after.Load(after);
            if (!ReferenceEquals(_beforeLoaded, document) || (_look == 1) != _beforeTextured)
            {
                _before.Load(_look == 1 ? document : document with { Images = null });
                _beforeLoaded = document;
                _beforeTextured = _look == 1;
            }

            if (_reframe)
            {
                _reframe = false;
                Reframe(document, after);
            }
        }

        float room = ImGui.GetContentRegionAvail().X, gap = 8f, width = MathF.Floor((room - gap) / 2f), height = 300f;
        Func<int, Vector3?>? tint = _look == 0 ? MaterialColor : null;
        RenderMode mode = _look == 1 ? RenderMode.Textured : RenderMode.Clay;
        View("Current model", _before!, mode, tint, width, height, false);
        ImGui.SameLine(0f, gap);
        View("After import", _after!, mode, tint, width, height, true);
        ImGui.SetNextItemWidth(Flow.Fit(170));
        ImGui.Combo("Show", ref _look, Looks, Looks.Length);
        ImGui.SameLine();
        ImGui.Checkbox("Bones", ref _showBones);
        ImGui.SameLine();
        if (ImGui.Button("Reset view")) { _reframe = true; _loadedKey = ""; }
        ImGui.SameLine();
        GeneralPage.Dim("Drag a picture to turn both; scroll to zoom; middle-drag to move.");
    }

    private bool _beforeTextured;

    private void Reframe(ModelDocument before, ModelDocument after)
    {
        (Vector3 Min, Vector3 Max)? a = FbxImport.Bounds(before), b = FbxImport.Bounds(after);
        if (a is null && b is null) return;
        Vector3 min = a is null ? b!.Value.Min : b is null ? a.Value.Min : Vector3.Min(a.Value.Min, b.Value.Min);
        Vector3 max = a is null ? b!.Value.Max : b is null ? a.Value.Max : Vector3.Max(a.Value.Max, b.Value.Max);
        _camera.Frame((min + max) / 2f, MathF.Max((max - min).Length() / 2f, 0.01f));
        _camera.NearPlane = MathF.Max(_camera.Distance * 0.01f, 0.001f);
        _camera.FarPlane = _camera.Distance * 50f + 100f;
    }

    private void View(string title, PreviewPanel panel, RenderMode mode, Func<int, Vector3?>? tint, float width, float height, bool isAfter)
    {
        ImGui.BeginGroup();
        ImGui.TextUnformatted(title);
        uint texture = panel.Render(_camera, mode, _showBones, tint, (int)width, (int)height);
        Vector2 at = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##" + title, new Vector2(width, height), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        ImGui.GetWindowDrawList().AddImage((IntPtr)texture, at, at + new Vector2(width, height), new Vector2(0, 1), new Vector2(1, 0));
        bool hovered = ImGui.IsItemHovered(), active = ImGui.IsItemActive();
        ImGuiIOPtr io = ImGui.GetIO();
        if (active && ImGui.IsMouseDragging(ImGuiMouseButton.Left)) _camera.Orbit(-io.MouseDelta.X * 0.01f, io.MouseDelta.Y * 0.01f);
        if (active && (ImGui.IsMouseDragging(ImGuiMouseButton.Middle) || ImGui.IsMouseDragging(ImGuiMouseButton.Right))) _camera.Pan(io.MouseDelta.X, io.MouseDelta.Y, height);
        if (hovered && io.MouseWheel != 0f) _camera.Zoom(io.MouseWheel);
        if (isAfter && _imported is { } imported)
        {
            string text = $"{_include.Count(x => x)} of {imported.Meshes.Count} meshes, {imported.Meshes.Where((_, i) => _include[i]).Sum(m => m.Indices.Length / 3):N0} triangles";
            ImGui.GetWindowDrawList().AddText(at + new Vector2(8, height - 22), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.8f)), text);
        }

        ImGui.EndGroup();
    }

    // A distinct colour for each material of the model; the legend and the mesh list use the same ones.
    private static Vector3? MaterialColor(int material)
    {
        float hue = (material * 0.618034f) % 1f;
        return Hsv(hue, 0.55f, 0.95f);
    }

    private static Vector3 Hsv(float h, float s, float v)
    {
        float r = MathF.Abs(h * 6f - 3f) - 1f, g = 2f - MathF.Abs(h * 6f - 2f), b = 2f - MathF.Abs(h * 6f - 4f);
        Vector3 rgb = new(Math.Clamp(r, 0f, 1f), Math.Clamp(g, 0f, 1f), Math.Clamp(b, 0f, 1f));
        return ((rgb - Vector3.One) * s + Vector3.One) * v;
    }

    private static uint Packed(Vector3 c) => ImGui.GetColorU32(new Vector4(c, 1f));

    // Each mesh with its colour (that of the material it has), its size and the material to give it, and a problem if it has one. The legend below lists the materials the chosen meshes use.
    private void Meshes(ModelData model)
    {
        ImportedModel imported = _imported!;
        bool skin = _replace || (_useSkeleton && imported.Bones.Count > 0 && model.Skeleton.Count > 0);
        ImGui.Dummy(new Vector2(0, 2));
        ImGui.BeginChild("meshes", new Vector2(0, -34), ImGuiChildFlags.Border);
        string[] materials = [.. model.Materials.Select(m => m.Name)];
        for (int i = 0; i < imported.Meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[i];
            ImGui.PushID(i);
            ImGui.Checkbox("##in", ref _include[i]);
            ImGui.SameLine();
            Vector2 at = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddRectFilled(at + new Vector2(0, 3), at + new Vector2(14, 17), Packed(MaterialColor(_material[i]) ?? Vector3.One), 3f);
            ImGui.Dummy(new Vector2(14, 0));
            ImGui.SameLine();
            ImGui.Text(Props.Elide($"{mesh.Name}  ({mesh.Indices.Length / 3:N0} triangles)", 300f));
            ImGui.SameLine(380f);
            ImGui.SetNextItemWidth(Flow.Fit(280));
            ImGui.Combo("##material", ref _material[i], materials, materials.Length);
            if (FbxImport.Problem(mesh, skin, model) is { } problem)
            {
                ImGui.SameLine();
                ImGui.TextColored(new Vector4(1f, 0.8f, 0.4f, 1f), problem);
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    private void Footer(ModelDocument document, ModelData model)
    {
        int picked = _imported is null ? 0 : _include.Count(x => x);
        bool ready = _imported is not null && picked > 0 && model.Materials.Count > 0 && (model.Skeleton.Count > 0 || _replace);
        ImGui.BeginDisabled(!ready);
        if (ImGui.Button($"Import {picked} Object{(picked == 1 ? "" : "s")}", new Vector2(150, 0)))
        {
            int[] meshes = [.. Enumerable.Range(0, _imported!.Meshes.Count).Where(i => _include[i])];
            int[] chosen = [.. meshes.Select(i => _material[i])];
            state.Edit(_replace ? FbxImport.ToReplaceEdit(model, 0, _imported, meshes, chosen) : _removeObjects ? FbxImport.ToReplaceObjectsEdit(model, 0, _imported, meshes, chosen, _useSkeleton && _imported.Bones.Count > 0, _rigidBone) : FbxImport.ToEdit(0, _imported, meshes, chosen, _useSkeleton && _imported.Bones.Count > 0, _rigidBone));
            state.FbxToImport = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel", new Vector2(110, 0)))
        {
            state.FbxToImport = null;
            ImGui.CloseCurrentPopup();
        }

        if (model.Materials.Count == 0 || (model.Skeleton.Count == 0 && !_replace))
        {
            ImGui.SameLine();
            GeneralPage.Dim(model.Materials.Count == 0 ? "The model needs a material first (Materials > Add Material)." : "The model has no bones for the objects to ride.");
        }
    }
}
