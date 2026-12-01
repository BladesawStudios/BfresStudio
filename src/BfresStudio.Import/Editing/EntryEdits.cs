using BfresSharp;
using BfresSharp.Model;
using static BfresStudio.Import.DocumentChanges;

namespace BfresStudio.Import;

/// <summary>Renames the objects, materials and bones of a file, and shows or hides its materials and bones.</summary>
/// <remarks>
/// A name that is renamed loses the hash the file stored it as and is written as text; undo puts the entry back with its hash. A bone's or material's new name goes into the file's animations
/// (<see cref="AnimationNames"/>).
/// </remarks>
internal sealed class EntryEdits(EditedFile edited)
{
    public FileChange Rename(ModelDocument doc, RenameShape e) => Rename(doc, e.Model, e.Shape, e.Name, m => m.Shapes, (s, n) => s.Name = n, (d, i, n) => ReplaceShape(d, e.Model, i, n));

    public FileChange Rename(ModelDocument doc, RenameMaterial e) => AnimationNames.Follow(edited, doc,
        Rename(doc, e.Model, e.Material, e.Name, m => m.Materials, (s, n) => s.Name = n, (d, i, n) => ReplaceMaterial(d, e.Model, i, x => x with { Name = n })), e.Model, e.Material, bone: false);

    public FileChange Rename(ModelDocument doc, RenameBone e) => AnimationNames.Follow(edited, doc,
        Rename(doc, e.Model, e.Bone, e.Name, m => m.Skeleton.Bones, (s, n) => s.Name = n, (d, i, n) => ReplaceBone(d, e.Model, i, x => x with { Name = n })), e.Model, e.Bone, bone: true);

    public FileChange MaterialVisible(ModelDocument doc, SetMaterialVisible e)
    {
        BfresSharp.Model.Material.Material material = edited.MaterialAt(e.Model, e.Material);
        bool was = material.Visible;
        material.Visible = e.Visible;
        return new(ReplaceMaterial(doc, e.Model, e.Material, m => m with { Visible = e.Visible }), () => material.Visible = was, () => material.Visible = e.Visible);
    }

    public FileChange BoneVisible(ModelDocument doc, SetBoneVisible e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Bone >= (uint)model.Skeleton.Bones.Count) throw new InvalidOperationException("That bone is not in the file.");
        BfresSharp.Model.Skeleton.Bone bone = model.Skeleton.Bones.Values[e.Bone];
        bool was = bone.Visible;
        bone.Visible = e.Visible;
        return new(ReplaceBone(doc, e.Model, e.Bone, b => b with { Visible = e.Visible }), () => bone.Visible = was, () => bone.Visible = e.Visible);
    }

    // Renames the dictionary key and the value, dropping the stored hash; undo restores it.
    private FileChange Rename<T>(ModelDocument doc, int modelIndex, int index, string name, Func<ResModel, ResDict<T>> dictionary, Action<T, string> setName, Func<ModelDocument, int, string, ModelDocument> show)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0) throw new InvalidOperationException("A name cannot be empty.");
        ResDict<T> dict = dictionary(edited.ModelAt(modelIndex));
        if ((uint)index >= (uint)dict.Count) throw new InvalidOperationException("That entry is not in the file.");
        string old = dict.Keys[index];
        if (old == trimmed) throw new InvalidOperationException("That is already its name.");
        if (dict.ContainsKey(trimmed)) throw new InvalidOperationException($"\"{trimmed}\" is already used.");
        T value = dict.Values[index];
        ulong? hash = dict.HashOf(index);
        Action reapply = () =>
        {
            dict.RemoveAt(index);
            dict.Insert(index, trimmed, value);
            setName(value, trimmed);
        };
        reapply();
        return new(show(doc, index, trimmed), () =>
        {
            dict.RemoveAt(index);
            dict.Insert(index, old, value, hash);
            setName(value, old);
        }, reapply);
    }
}
