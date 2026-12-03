using BfresSharp;
using BfresSharp.Model;

namespace BfresStudio.Import;

/// <summary>Applies edits to the <see cref="ResFile"/> a document was read from, with undo and redo, and writes it back.</summary>
/// <remarks>
/// The file is edited in place, so everything the studio does not read (user data, render states, parameters) is written back as it was. Each kind of edit is made by a class of its own, and
/// <see cref="EditHistory"/> keeps what was done for undo and redo. Several edits made as one are refused as a whole if any of them is.
/// </remarks>
public sealed class BfresEditor : IModelEditor
{
    private readonly EditedFile _file;
    private readonly EditHistory _history = new();
    private readonly EntryEdits _entries;
    private readonly ObjectEdits _objects;
    private readonly LevelEdits _levels;
    private readonly SkeletonEdits _skeletons;
    private readonly MaterialEdits _materials;
    private readonly SettingEdits _settings;
    private readonly TextureEdits _textures;
    private readonly TextureRenames _renames;
    private readonly LayeredTextures _layered = new();
    private readonly SlotLayers _slots;
    private readonly TextureLayers _layers;
    private readonly AnimationEdits _animations;

    public BfresEditor(ResFile file, Func<string, byte[]?>? readModel = null, IReadOnlyDictionary<ulong, string>? names = null,
        TextureFinder? findTextures = null)
    {
        _file = new(file, names);
        _entries = new(_file);
        _objects = new(_file);
        _levels = new(_file);
        _skeletons = new(_file);
        _textures = new(_file);
        _renames = new(_file, _textures);
        _layers = new(_file, _textures);
        _slots = new(_layers);
        _materials = new(_file, readModel, new CopiedTextures(_textures, findTextures));
        _settings = new(_file);
        _animations = new(_file);
    }

    public string? UndoLabel => _history.UndoLabel;

    public string? RedoLabel => _history.RedoLabel;

    public IReadOnlyList<string> UndoLabels => _history.UndoLabels;

    public IReadOnlyList<string> RedoLabels => _history.RedoLabels;

    public bool Dirty => _history.Dirty;

    public IReadOnlySet<int> RemovedShapes(int model) => _file.RemovedShapes(model);

    public int OriginalMaterial(int model, int index) => _file.OriginalMaterial(model, index);

    public byte[] Write() => BfresFile.Write(_file.File);

    public byte[] WritePreview(ModelDocument document) => _textures.Preview(document, Write);

    public ShadedFrame? LayerPicture(ModelDocument document, string texture, int layer) => _layers.Picture(document, texture, layer);

    public void MarkSaved() => _history.MarkSaved();

    public ModelDocument Apply(ModelDocument current, ModelEdit edit)
    {
        FileChange change = Make(current, edit);
        _history.Add(edit, current, change);
        return change.After;
    }

    public ModelDocument Undo() => _history.Undo();

    public ModelDocument Redo() => _history.Redo();

    private FileChange Make(ModelDocument doc, ModelEdit edit) => edit switch
    {
        SetMaterialVisible e => _entries.MaterialVisible(doc, e),
        SetBoneVisible e => _entries.BoneVisible(doc, e),
        RenameShape e => _entries.Rename(doc, e),
        RenameMaterial e => _entries.Rename(doc, e),
        RenameBone e => _entries.Rename(doc, e),
        DeleteShape e => _objects.Delete(doc, e),
        AddShapes e => _objects.Add(doc, e),
        RegenerateLevels e => _levels.Regenerate(doc, e),
        ReplaceSkeleton e => _skeletons.Replace(doc, e),
        DeleteBone e => _skeletons.DeleteBone(doc, e),
        AddMaterial e => _materials.Add(doc, e),
        ReplaceMaterialWith e => _materials.Replace(doc, e),
        DeleteMaterial e => _materials.Delete(doc, e),
        SetMaterialTexture e => _materials.SetTexture(doc, e),
        SetShapeMaterial e => _materials.SetOnShape(doc, e),
        SetMaterialSetting e => _settings.Set(doc, e),
        SetShaderSettings e => _settings.SetShader(doc, e),
        AddTexture e => _textures.AddPicture(doc, e),
        AddGameTexture e => _textures.AddFromGame(doc, e),
        DeleteTexture e => _textures.Delete(doc, e),
        RenameTexture e => _renames.Rename(doc, e),
        ReplaceTextureLayer e => _layers.Replace(doc, e),
        AddLayeredTexture e => _layered.Add(doc, e),
        SetSlotLayer e => _slots.Set(doc, e),
        SetTextureFormat e => _textures.SetFormat(doc, e),
        SetTextureChannels e => _textures.SetChannels(doc, e),
        ReplaceTexture e => _textures.Replace(doc, e),
        ImportAnimations e => _animations.Import(doc, e),
        Batch e => Several(doc, e),
        _ => throw new InvalidOperationException("That edit is not supported."),
    };

    // A refused edit undoes the ones before it.
    private FileChange Several(ModelDocument doc, Batch batch)
    {
        List<Action> reverts = [], reapplies = [];
        ModelDocument now = doc;
        try
        {
            foreach (ModelEdit one in batch.Edits)
            {
                (now, Action revert, Action reapply) = Make(now, one);
                reverts.Add(revert);
                reapplies.Add(reapply);
            }
        }
        catch
        {
            for (int i = reverts.Count - 1; i >= 0; i--) reverts[i]();
            throw;
        }

        return new(now, () => { for (int i = reverts.Count - 1; i >= 0; i--) reverts[i](); }, () => { foreach (Action again in reapplies) again(); });
    }
}
