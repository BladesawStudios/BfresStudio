using System.Numerics;
using BfresStudio.Fbx;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The two FBX windows: the import window, where the objects of a picked file are chosen, given materials and bound to the model, and the export window, where the user says what goes into the file.</summary>
/// <remarks>
/// The import window reads the file again whenever a setting that changes how it is read (turn, scale, flipped V) changes; the file is small enough that this is instant. Nothing touches the model until Import,
/// which is one edit, so one undo takes all the objects back.
/// </remarks>
public sealed class FbxDialogs(StudioState state)
{
    private const string ImportTitle = "Import FBX", ExportTitle = "Export FBX";
    private static readonly string[] Turns = ["Not turned", "Turn +90 degrees about X", "Turn -90 degrees about X"];

    private FbxSource? _source;
    private ImportedModel? _imported;
    private string? _error;
    private int _turn;
    private float _scale = 1f;
    private bool _flipV = true, _useSkeleton = true, _replace, _opened, _exportSkeleton = true, _exportTextures = true, _exportOpened;
    private int _rigidBone;
    private (int Turn, float Scale, bool Flip) _readWith;
    private bool[] _include = [];
    private int[] _material = [];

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
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(820f, window.X - 40f), MathF.Min(600f, window.Y - 40f)));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        bool open = true;
        if (ImGui.BeginPopupModal(ImportTitle, ref open, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            Read();
            GeneralPage.Dim(_source!.Path);
            Settings();
            if (_error is not null) ImGui.TextColored(new Vector4(1f, 0.5f, 0.4f, 1f), _error);
            else if (_imported is not null) Body(model);
            Footer(model);
            ImGui.EndPopup();
        }
        else if (!open || !ImGui.IsPopupOpen(ImportTitle)) state.FbxToImport = null;

        ImGui.PopStyleVar();
    }

    private void Read()
    {
        (int, float, bool) now = (_turn, _scale, _flipV);
        if (_imported is not null && now == _readWith) return;
        _readWith = now;
        try
        {
            _imported = FbxImport.Read(_source!.Bytes, _source.Name, new ModelImportOptions(ScaleMultiplier: _scale, RotateXDegrees: _turn switch { 1 => 90f, 2 => -90f, _ => 0f }, FlipV: _flipV));
            _error = null;
            if (_include.Length != _imported.Meshes.Count)
            {
                _include = [.. _imported.Meshes.Select(m => m.Indices.Length >= 3)];
                _material = state.Document is { Models.Count: > 0 } d ? FbxImport.GuessMaterials(d.Models[0], _imported) : new int[_imported.Meshes.Count];
            }

            if (_imported.Bones.Count == 0) _useSkeleton = false;
        }
        catch (InvalidDataException e)
        {
            _imported = null;
            _error = e.Message;
        }
    }

    private void Settings()
    {
        ImGui.SetNextItemWidth(220);
        ImGui.Combo("Turn", ref _turn, Turns, Turns.Length);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(110);
        ImGui.InputFloat("Scale", ref _scale, 0f, 0f, "%.4g");
        if (_scale <= 0f) _scale = 1f;
        ImGui.SameLine();
        ImGui.Checkbox("Flip V", ref _flipV);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("FBX measures the texture's V from the bottom and the game from the top; leave this on unless the pictures come out upside down.");
        ImGui.Separator();
    }

    private void Body(ModelData model)
    {
        ImportedModel imported = _imported!;
        if (imported.Bones.Count == 0) _replace = false;
        ImGui.BeginDisabled(imported.Bones.Count == 0);
        ImGui.Checkbox("Replace the skeleton and objects with the file's", ref _replace);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(imported.Bones.Count == 0 ? "The file has no bones." : "Deletes every object of the model, makes the file's bones the model's skeleton and skins the chosen meshes to them. Animations and attachments that name the old bones will not match. One undo brings the old model back.");
        bool hasBones = imported.Bones.Count > 0 && model.Skeleton.Count > 0 && !_replace;
        ImGui.BeginDisabled(!hasBones);
        ImGui.Checkbox("Bind to this model's skeleton", ref _useSkeleton);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Skinned meshes get the weights of the bones of this model that have the same names. Off, every mesh rides one bone, as it was exported.");
        bool skin = _replace || (_useSkeleton && hasBones);
        if (_replace) ImGui.TextColored(new Vector4(1f, 0.8f, 0.4f, 1f), $"The model's {model.Shapes.Count} object(s) and {model.Skeleton.Count} bone(s) will be replaced by the file's {imported.Bones.Count} bone(s).");
        else if (!skin)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(260);
            string[] bones = [.. model.Skeleton.Select(b => b.Name)];
            _rigidBone = Math.Clamp(_rigidBone, 0, Math.Max(bones.Length - 1, 0));
            ImGui.Combo("Rides bone", ref _rigidBone, bones, bones.Length);
        }
        else if (FbxImport.UnmatchedBones(model, imported) is { Count: > 0 } missing)
        {
            ImGui.TextColored(new Vector4(1f, 0.8f, 0.4f, 1f), $"{missing.Count} bone(s) of the file are not in this model and give no weight: {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? ", ..." : "")}");
        }

        ImGui.Dummy(new Vector2(0, 2));
        GeneralPage.Dim(string.Join("  ", imported.Notes.TakeLast(2)));
        ImGui.BeginChild("meshes", new Vector2(0, -34), ImGuiChildFlags.Border);
        string[] materials = [.. model.Materials.Select(m => m.Name)];
        for (int i = 0; i < imported.Meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[i];
            ImGui.PushID(i);
            ImGui.Checkbox($"##in", ref _include[i]);
            ImGui.SameLine();
            ImGui.Text(Props.Elide($"{mesh.Name}  ({mesh.Indices.Length / 3:N0} triangles)", 280f));
            ImGui.SameLine(330f);
            ImGui.SetNextItemWidth(250);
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

    private void Footer(ModelData model)
    {
        int picked = _imported is null ? 0 : _include.Count(x => x);
        bool ready = _imported is not null && picked > 0 && model.Materials.Count > 0 && (model.Skeleton.Count > 0 || _replace);
        ImGui.BeginDisabled(!ready);
        if (ImGui.Button($"Import {picked} Object{(picked == 1 ? "" : "s")}", new Vector2(150, 0)))
        {
            int[] meshes = [.. Enumerable.Range(0, _imported!.Meshes.Count).Where(i => _include[i])];
            int[] chosen = [.. meshes.Select(i => _material[i])];
            state.Edit(_replace ? FbxImport.ToReplaceEdit(model, 0, _imported, meshes, chosen) : FbxImport.ToEdit(0, _imported, meshes, chosen, _useSkeleton && _imported.Bones.Count > 0, _rigidBone));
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
