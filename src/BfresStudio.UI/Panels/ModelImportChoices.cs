namespace BfresStudio.UI;

/// <summary>What the user has chosen in the import window for the file that waits there: how it is read, what the import does to the model, and which meshes come with which materials.</summary>
/// <remarks>
/// <see cref="Read"/> reads the file again when a setting that changes how it is read has changed, and counts each reading. The meshes start ticked where they have triangles, each with the model's
/// material of the same name as its own.
/// </remarks>
internal sealed class ModelImportChoices(ModelSource source, bool adding)
{
    // How the file is read.
    public int Turn;
    public float Scale = 1f;

    // What the import does.
    public bool Bind = true, Replace, RemoveObjects = !adding;
    public int RigidBone;
    public bool[] Include = [];
    public int[] Material = [];

    private (int Turn, float Scale)? _readWith;

    public ModelSource Source => source;

    public ImportedModel? Imported { get; private set; }

    // What was wrong with the file at the last reading, or null.
    public string? Error { get; private set; }

    public int Readings { get; private set; }

    public int[] Meshes => [.. Enumerable.Range(0, Include.Length).Where(i => Include[i])];

    public int[] Materials => [.. Meshes.Select(i => Material[i])];

    public void Read(ModelData model)
    {
        var now = (Turn, Scale);
        if (_readWith == now) return;
        _readWith = now;
        Readings++;
        ModelImportOptions options = new(Scale, Turn switch { 1 => 90f, 2 => -90f, 3 => 180f, _ => 0f });
        try
        {
            Imported = source.Read(options);
            Error = null;
            if (Include.Length != Imported.Meshes.Count)
            {
                Include = [.. Imported.Meshes.Select(m => m.Indices.Length >= 3)];
                Material = ModelImport.GuessMaterials(model, Imported);
            }

            if (Imported.Bones.Count == 0) Bind = Replace = false;
        }
        catch (InvalidDataException e)
        {
            Imported = null;
            Error = e.Message;
        }
    }

    // Whether the meshes get the weights of bones: those of the file's own skeleton, or the model's bones of the same names.
    public bool Skinned(ModelData model) => Replace || (Bind && Imported is { Bones.Count: > 0 } && model.Skeleton.Count > 0);

    public ModelEdit Edit(ModelData model)
    {
        ImportedModel imported = Imported ?? throw new InvalidOperationException("There is no file to import.");
        bool bound = Bind && imported.Bones.Count > 0;
        if (Replace) return ModelImport.ToReplaceEdit(model, 0, imported, Meshes, Materials);
        return RemoveObjects ? ModelImport.ToReplaceObjectsEdit(model, 0, imported, Meshes, Materials, bound, RigidBone) : ModelImport.ToEdit(0, imported, Meshes, Materials, bound, RigidBone);
    }
}
