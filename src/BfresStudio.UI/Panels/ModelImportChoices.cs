using System.Numerics;

namespace BfresStudio.UI;

/// <summary>What the user has chosen in the import window for the file that waits there: which model it is for, how it is read, what the import does, and which meshes come with which materials.</summary>
/// <remarks>
/// <see cref="Read"/> rereads on any change that affects reading, picking the model by shared names the first time. Meshes start ticked with same-named materials. Normal-only differences keep the
/// object until asked. New objects get detail levels unless turned off.
/// </remarks>
internal sealed class ModelImportChoices(ModelSource source, bool adding, int preferred, ObjectTargets? targets = null)
{
    public int Model = targets?.Model ?? preferred;

    // The objects the meshes take the place of, when it is only some.
    public ObjectTargets? Targets => targets;

    // The turn is in degrees per axis.
    public Vector3 Turn;
    public float Scale = 1f;

    public bool Bind = true, Replace, RemoveObjects = !adding && targets is null;
    public int RigidBone;

    // How many further detail levels every new object gets; -1 goes by the file.
    public int LevelCount = -1;
    public bool[] Include = [];
    public int[] Material = [];
    public bool[] Relight = [];

    private (int Model, Vector3 Turn, float Scale)? _readWith;
    private ImportedModel? _original;
    // -1 until the file's model is known.
    private int _originalOf = -1;
    private ImportMatch _match = ImportMatch.None;

    public ModelSource Source => source;

    public ImportedModel? Imported { get; private set; }

    public string? Error { get; private set; }

    public int Readings { get; private set; }

    public int[] Meshes => [.. Enumerable.Range(0, Include.Length).Where(i => Include[i])];

    public int[] Materials => [.. Meshes.Select(i => Material[i])];

    public void Read(ModelDocument document)
    {
        var now = (Model, Turn, Scale);
        if (_readWith == now) return;
        Readings++;
        ModelImportOptions options = new(Scale, Turn);
        try
        {
            ImportedModel read = source.Read(options);
            if (_originalOf < 0 && targets is null) Model = ModelMatch.Best(document, read, Model);
            ImportedModel original = OriginalOf(document);
            ModelData model = document.Models[Model];
            Imported = RestScale.Restore(original, read);
            _match = ImportMatch.Of(model, original, Imported);
            Error = null;
            if (Include.Length != Imported.Meshes.Count)
            {
                Include = [.. Imported.Meshes.Select(m => m.Indices.Length >= 3)];
                Material = ModelImport.GuessMaterials(model, Imported);
                // A mesh in the place of an object starts with that object's material.
                if (targets is not null)
                    for (int k = 0; k < Material.Length && k < targets.Shapes.Count; k++)
                        if ((uint)targets.Shapes.Order().ElementAt(k) < (uint)model.Shapes.Count) Material[k] = model.Shapes[targets.Shapes.Order().ElementAt(k)].MaterialIndex;
                Relight = new bool[Imported.Meshes.Count];
            }

            if (Imported.Bones.Count == 0) Bind = Replace = false;
        }
        catch (Exception e) when (e is InvalidDataException or DamagedFileException)
        {
            Imported = null;
            Error = e.Message;
        }

        _readWith = (Model, Turn, Scale);
    }

    // Another model resets the choices that name materials and bones.
    private ImportedModel OriginalOf(ModelDocument document)
    {
        if (_originalOf == Model && _original is { } known) return known;
        _original = source.Original(document, Model);
        _originalOf = Model;
        (Include, RigidBone) = ([], 0);
        return _original;
    }

    public bool Skinned(ModelData model) => Replace || (Bind && Imported is { Bones.Count: > 0 } && model.Skeleton.Count > 0);

    public bool Keeps(int mesh) => Keeping && Match.Kept.ContainsKey(mesh);

    public bool Relit(int mesh) => Keeping && _match.Relit.Contains(mesh);

    private bool Keeping => Replace ? _match.Skeleton : RemoveObjects && Bind;

    private ImportMatch Match => _match.Without(Enumerable.Range(0, Relight.Length).Where(i => Relight[i]).ToHashSet());

    public bool Changes(ModelData model)
    {
        if (targets is not null || (Replace ? !_match.Skeleton : !RemoveObjects)) return true;
        int[] meshes = Meshes;
        return meshes.Any(i => !Keeps(i) || model.Shapes[Match.Kept[i]].MaterialIndex != Material[i]) || model.Shapes.Count - _match.Unwritten.Count > meshes.Length;
    }

    public ModelEdit Edit(ModelData model)
    {
        ModelEdit edit = Unlevelled(model);
        return DetailLevels.Given(edit, model, LevelCount < 0 ? null : LevelCount);
    }

    private ModelEdit Unlevelled(ModelData model)
    {
        ImportedModel imported = Imported ?? throw new InvalidOperationException("There is no file to import.");
        bool bound = Bind && imported.Bones.Count > 0;
        if (targets is not null) return ModelImport.ToReplaceSelectedEdit(model, Model, imported, Meshes, Materials, bound, RigidBone, targets.Shapes);
        if (Replace) return ModelImport.ToReplaceEdit(model, Model, imported, Meshes, Materials, Match);
        return RemoveObjects ? ModelImport.ToReplaceObjectsEdit(model, Model, imported, Meshes, Materials, bound, RigidBone, Match) : ModelImport.ToEdit(model, Model, imported, Meshes, Materials, bound, RigidBone);
    }
}
