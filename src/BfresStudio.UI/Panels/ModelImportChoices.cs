using System.Numerics;

namespace BfresStudio.UI;

/// <summary>What the user has chosen in the import window for the file that waits there: which model it is for, how it is read, what the import does, and which meshes come with which materials.</summary>
/// <remarks>
/// <see cref="Read"/> reads the file again when the model or a setting that changes how it is read has changed, and counts each reading; the first reading picks the model by the names the file shares with it.
/// The meshes start ticked where they have triangles, each with the model's material of the same name as its own. A mesh that differs from an object only in its normals leaves the object as it is until its normals are asked for. Objects that are made get levels of detail unless those are turned off.
/// </remarks>
internal sealed class ModelImportChoices(ModelSource source, bool adding, int preferred)
{
    // The position of the model the import is for.
    public int Model = preferred;

    // How the file is read: the turn is in degrees about each axis.
    public Vector3 Turn;
    public float Scale = 1f;

    // What the import does.
    public bool Bind = true, Replace, RemoveObjects = !adding, MakeLevels = true;
    public int RigidBone;
    public bool[] Include = [];
    public int[] Material = [];
    public bool[] Relight = [];

    private (int Model, Vector3 Turn, float Scale)? _readWith;
    private ImportedModel? _original;
    // The model the original is of, or -1 before the file has told which it is for.
    private int _originalOf = -1;
    private ImportMatch _match = ImportMatch.None;

    public ModelSource Source => source;

    public ImportedModel? Imported { get; private set; }

    // What was wrong with the file at the last reading, or null.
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
            if (_originalOf < 0) Model = ModelMatch.Best(document, read, Model);
            ImportedModel original = OriginalOf(document);
            ModelData model = document.Models[Model];
            Imported = RestScale.Restore(original, read);
            _match = ImportMatch.Of(model, original, Imported);
            Error = null;
            if (Include.Length != Imported.Meshes.Count)
            {
                Include = [.. Imported.Meshes.Select(m => m.Indices.Length >= 3)];
                Material = ModelImport.GuessMaterials(model, Imported);
                Relight = new bool[Imported.Meshes.Count];
            }

            if (Imported.Bones.Count == 0) Bind = Replace = false;
        }
        catch (InvalidDataException e)
        {
            Imported = null;
            Error = e.Message;
        }

        _readWith = (Model, Turn, Scale);
    }

    // What a file that changes nothing of the model would hold. Taking up another model starts the choices that name its materials and bones over.
    private ImportedModel OriginalOf(ModelDocument document)
    {
        if (_originalOf == Model && _original is { } known) return known;
        _original = source.Original(document, Model);
        _originalOf = Model;
        (Include, RigidBone) = ([], 0);
        return _original;
    }

    // Whether the meshes get the weights of bones: those of the file's own skeleton, or the model's bones of the same names.
    public bool Skinned(ModelData model) => Replace || (Bind && Imported is { Bones.Count: > 0 } && model.Skeleton.Count > 0);

    // Whether a mesh stands for an object of the model that the import leaves as it is.
    public bool Keeps(int mesh) => Keeping && Match.Kept.ContainsKey(mesh);

    // Whether a mesh differs from an object it could leave as it is only in its normals.
    public bool Relit(int mesh) => Keeping && _match.Relit.Contains(mesh);

    // Whether what the import does lets objects stay.
    private bool Keeping => Replace ? _match.Skeleton : RemoveObjects && Bind;

    private ImportMatch Match => _match.Without(Enumerable.Range(0, Relight.Length).Where(i => Relight[i]).ToHashSet());

    // Whether the import would do anything to the model.
    public bool Changes(ModelData model)
    {
        if (Replace ? !_match.Skeleton : !RemoveObjects) return true;
        int[] meshes = Meshes;
        return meshes.Any(i => !Keeps(i) || model.Shapes[Match.Kept[i]].MaterialIndex != Material[i]) || model.Shapes.Count - _match.Unwritten.Count > meshes.Length;
    }

    public ModelEdit Edit(ModelData model)
    {
        ModelEdit edit = Unlevelled(model);
        return MakeLevels ? DetailLevels.Given(edit, model) : edit;
    }

    private ModelEdit Unlevelled(ModelData model)
    {
        ImportedModel imported = Imported ?? throw new InvalidOperationException("There is no file to import.");
        bool bound = Bind && imported.Bones.Count > 0;
        if (Replace) return ModelImport.ToReplaceEdit(model, Model, imported, Meshes, Materials, Match);
        return RemoveObjects ? ModelImport.ToReplaceObjectsEdit(model, Model, imported, Meshes, Materials, bound, RigidBone, Match) : ModelImport.ToEdit(model, Model, imported, Meshes, Materials, bound, RigidBone);
    }
}
