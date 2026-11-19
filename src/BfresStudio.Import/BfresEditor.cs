using BfresSharp;
using BfresSharp.Model;

namespace BfresStudio.Import;

/// <summary>Applies edits to the <see cref="ResFile"/> a document was read from, with undo and redo, and writes it back.</summary>
/// <remarks>
/// <para>
/// The file is edited in place, so everything the studio does not read (animations, user data, render states, parameters) is written back as it was. Each edit changes the file, and keeps the document
/// before and after it plus the two steps that take the file back and forward, so undo and redo never look at the document to work out what to do. A name that is renamed loses the hash the file stored it
/// as and is written as text; undo puts the entry back with its hash.
/// </para>
/// <para>
/// Dirty compares the top of the undo stack with the one that was there when the file was last written, so undoing back to the saved state is clean again and a new edit after an undo never looks clean.
/// </para>
/// </remarks>
public sealed partial class BfresEditor(ResFile file, Func<string, byte[]?>? readModel = null) : IModelEditor
{
    private sealed record Step(ModelEdit Edit, ModelDocument Before, ModelDocument After, Action Revert, Action Reapply);

    private readonly List<Step> _undo = [], _redo = [];
    private readonly Dictionary<int, List<int>> _order = [];
    private readonly Dictionary<int, HashSet<int>> _removed = [];
    private readonly Dictionary<int, List<int>> _materialOrder = [];
    private Step? _saved;

    public string? UndoLabel => _undo.Count == 0 ? null : _undo[^1].Edit.Label;

    public string? RedoLabel => _redo.Count == 0 ? null : _redo[^1].Edit.Label;

    public bool Dirty => !ReferenceEquals(_undo.Count == 0 ? null : _undo[^1], _saved);

    public IReadOnlySet<int> RemovedShapes(int model) => _removed.TryGetValue(model, out HashSet<int>? set) ? set : new HashSet<int>();

    public int OriginalMaterial(int model, int index) => _materialOrder.TryGetValue(model, out List<int>? order) && (uint)index < (uint)order.Count ? order[index] : index;

    public byte[] Write() => BfresFile.Write(file);

    public void MarkSaved() => _saved = _undo.Count == 0 ? null : _undo[^1];

    public ModelDocument Apply(ModelDocument current, ModelEdit edit)
    {
        (ModelDocument after, Action revert, Action reapply) = Make(current, edit);
        _undo.Add(new Step(edit, current, after, revert, reapply));
        _redo.Clear();
        return after;
    }

    public ModelDocument Undo()
    {
        Step step = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        step.Revert();
        _redo.Add(step);
        return step.Before;
    }

    public ModelDocument Redo()
    {
        Step step = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        step.Reapply();
        _undo.Add(step);
        return step.After;
    }

    private (ModelDocument After, Action Revert, Action Reapply) Make(ModelDocument doc, ModelEdit edit) => edit switch
    {
        SetMaterialVisible e => MaterialVisible(doc, e),
        SetBoneVisible e => BoneVisible(doc, e),
        RenameShape e => Rename(doc, e.Model, e.Shape, e.Name, m => m.Shapes, (s, n) => s.Name = n, (d, i, n) => ReplaceShape(d, e.Model, i, n)),
        RenameMaterial e => Rename(doc, e.Model, e.Material, e.Name, m => m.Materials, (s, n) => s.Name = n, (d, i, n) => ReplaceMaterial(d, e.Model, i, x => x with { Name = n })),
        RenameBone e => Rename(doc, e.Model, e.Bone, e.Name, m => m.Skeleton.Bones, (s, n) => s.Name = n, (d, i, n) => ReplaceBone(d, e.Model, i, x => x with { Name = n })),
        DeleteShape e => Delete(doc, e),
        AddShapes e => AddShapesTo(doc, e),
        ReplaceSkeleton e => ReplaceSkeletonOf(doc, e),
        DeleteMaterial e => DeleteMaterialAt(doc, e),
        DeleteBone e => DeleteBoneAt(doc, e),
        AddTexture e => AddTextureTo(doc, e.Name, name => TextureBaker.Bake(name, e.Plan, e.Rgba, e.Width, e.Height)),
        AddGameTexture e => AddTextureTo(doc, e.Name, name => BntxSharp.BntxFile.Load(e.Bntx).Textures.FirstOrDefault(t => t.Name == name) ?? throw new InvalidOperationException($"\"{name}\" is not in that texture file.")),
        DeleteTexture e => DeleteTextureAt(doc, e),
        AddMaterial e => AddMaterialTo(doc, e),
        SetMaterialTexture e => SetTexture(doc, e),
        SetShapeMaterial e => SetShapeMaterialOf(doc, e),
        Batch e => Several(doc, e),
        _ => throw new InvalidOperationException("That edit is not supported."),
    };

    // The edits one after the other, each on the document the one before made; if one is refused the ones already made are taken back before the refusal goes on.
    private (ModelDocument, Action, Action) Several(ModelDocument doc, Batch batch)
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

        return (now, () => { for (int i = reverts.Count - 1; i >= 0; i--) reverts[i](); }, () => { foreach (Action again in reapplies) again(); });
    }

    private ResModel ModelAt(int index) => (uint)index < (uint)file.Models.Count ? file.Models.Values[index] : throw new InvalidOperationException("That model is not in the file.");

    private (ModelDocument, Action, Action) MaterialVisible(ModelDocument doc, SetMaterialVisible e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        BfresSharp.Model.Material.Material material = model.Materials.Values[e.Material];
        bool was = material.Visible;
        material.Visible = e.Visible;
        return (ReplaceMaterial(doc, e.Model, e.Material, m => m with { Visible = e.Visible }), () => material.Visible = was, () => material.Visible = e.Visible);
    }

    private (ModelDocument, Action, Action) BoneVisible(ModelDocument doc, SetBoneVisible e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Bone >= (uint)model.Skeleton.Bones.Count) throw new InvalidOperationException("That bone is not in the file.");
        BfresSharp.Model.Skeleton.Bone bone = model.Skeleton.Bones.Values[e.Bone];
        bool was = bone.Visible;
        bone.Visible = e.Visible;
        return (ReplaceBone(doc, e.Model, e.Bone, b => b with { Visible = e.Visible }), () => bone.Visible = was, () => bone.Visible = e.Visible);
    }

    // A rename changes the dictionary's key and the value's own name. The key's hash is dropped (a name that is written out is text), and undo puts the entry back with the hash it had.
    private (ModelDocument, Action, Action) Rename<T>(ModelDocument doc, int modelIndex, int index, string name, Func<ResModel, ResDict<T>> dictionary, Action<T, string> setName, Func<ModelDocument, int, string, ModelDocument> show)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0) throw new InvalidOperationException("A name cannot be empty.");
        ResDict<T> dict = dictionary(ModelAt(modelIndex));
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
        return (show(doc, index, trimmed), () =>
        {
            dict.RemoveAt(index);
            dict.Insert(index, old, value, hash);
            setName(value, old);
        }, reapply);
    }

    private (ModelDocument, Action, Action) Delete(ModelDocument doc, DeleteShape e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Shape >= (uint)model.Shapes.Count) throw new InvalidOperationException("That object is not in the file.");
        if (!_order.TryGetValue(e.Model, out List<int>? order)) _order[e.Model] = order = [.. Enumerable.Range(0, model.Shapes.Count)];
        if (!_removed.TryGetValue(e.Model, out HashSet<int>? removed)) _removed[e.Model] = removed = [];
        string key = model.Shapes.Keys[e.Shape];
        BfresSharp.Model.Geometry.Shape shape = model.Shapes.Values[e.Shape];
        ulong? hash = model.Shapes.HashOf(e.Shape);
        int original = order[e.Shape];
        int buffer = shape.VertexBufferIndex;
        BfresSharp.Model.Geometry.VertexBuffer? orphan = null;
        uint total = model.TotalVertexCount;
        Action reapply = () =>
        {
            model.Shapes.RemoveAt(e.Shape);
            order.RemoveAt(e.Shape);
            if (original >= 0) removed.Add(original);
            // The vertex buffer goes with its last shape; the shapes after it in the buffer list move up one.
            if ((uint)buffer < (uint)model.VertexBuffers.Count && !model.Shapes.Values.Any(s => s.VertexBufferIndex == buffer))
            {
                orphan = model.VertexBuffers[buffer];
                model.VertexBuffers.RemoveAt(buffer);
                foreach (BfresSharp.Model.Geometry.Shape other in model.Shapes.Values)
                    if (other.VertexBufferIndex > buffer) other.VertexBufferIndex--;
                model.TotalVertexCount = total >= orphan.VertexCount ? total - orphan.VertexCount : 0;
            }
        };
        reapply();
        ModelData data = doc.Models[e.Model];
        ModelData changed = data with { Shapes = [.. data.Shapes.Where((_, i) => i != e.Shape)] };
        return (doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () =>
        {
            if (orphan is not null)
            {
                foreach (BfresSharp.Model.Geometry.Shape other in model.Shapes.Values)
                    if (other.VertexBufferIndex >= buffer) other.VertexBufferIndex++;
                model.VertexBuffers.Insert(buffer, orphan);
                model.TotalVertexCount = total;
                orphan = null;
            }

            model.Shapes.Insert(e.Shape, key, shape, hash);
            order.Insert(e.Shape, original);
            if (original >= 0) removed.Remove(original);
        }, reapply);
    }

    // The texture goes into the first BNTX the file carries. A file that carries none keeps its textures in the game's Tex folder, which an edit of this file cannot add to.
    private (ModelDocument, Action, Action) AddTextureTo(ModelDocument doc, string wanted, Func<string, BntxSharp.BntxTexture> make)
    {
        string name = wanted.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        if (doc.Textures.Any(t => t.Name == name)) throw new InvalidOperationException($"\"{name}\" is already a texture of this file.");
        string? key = file.ExternalFiles.Keys.FirstOrDefault(k => BntxSharp.BntxFile.IsBntx(file.ExternalFiles[k].Data.Span));
        bool created = false;
        if (key is null)
        {
            // A file with no BNTX of its own gets one. A file that lists its externals as hashes (the module system's) cannot hold an embedded file.
            if (file.ExternalStringHashes.Count > 0) throw new InvalidOperationException("This file lists its external files by hash, so it cannot carry textures of its own.");
            key = "textures.bntx";
            created = true;
        }

        // A new BNTX cannot be written empty, so it is put in the file once it has its first texture.
        BfresSharp.Model.ExternalFile external = created ? new BfresSharp.Model.ExternalFile() : file.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data;
        BntxSharp.BntxFile bntx = created ? new BntxSharp.BntxFile { Name = "textures" } : BntxSharp.BntxFile.Load(before.Span);
        BntxSharp.BntxTexture texture = make(name);
        bntx.Textures.Add(texture);
        ReadOnlyMemory<byte> after = bntx.Save();
        external.Data = after;
        if (created) file.ExternalFiles.Insert(file.ExternalFiles.Count, key, external);
        TextureImage? image = TextureLoader.Decode(texture);
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures, new TextureInfo(texture.Name, texture.Format.ToString(), texture.Width, texture.Height, texture.Depth, texture.ArrayLength, texture.MipCount)],
            Images = image is null ? doc.Images : [.. doc.Images ?? [], image],
        };
        return (next, () =>
        {
            external.Data = before;
            if (created) file.ExternalFiles.RemoveAt(file.ExternalFiles.Count - 1);
        }, () =>
        {
            if (created) file.ExternalFiles.Insert(file.ExternalFiles.Count, key, external);
            external.Data = after;
        });
    }

    // Every slot of every material that names the texture is cleared, so nothing is left pointing at it, and the texture leaves the list. A texture this file carries also comes out of the BNTX that holds it (a BNTX that
    // would be left empty cannot be written, so it leaves the file instead); a texture of the game's Tex folder was never in the file, so only the references go and the game's files are not touched.
    private (ModelDocument, Action, Action) DeleteTextureAt(ModelDocument doc, DeleteTexture e)
    {
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        List<(BfresSharp.Model.Material.Material Material, int Slot, int Model, int Index)> slots = [];
        for (int m = 0; m < file.Models.Count; m++)
        {
            ResModel model = file.Models.Values[m];
            for (int i = 0; i < model.Materials.Count; i++)
            {
                BfresSharp.Model.Material.Material material = model.Materials.Values[i];
                for (int slot = 0; slot < material.TextureRefs.Count; slot++)
                    if (material.TextureRefs[slot] == e.Name) slots.Add((material, slot, m, i));
            }
        }

        string? key = null;
        BntxSharp.BntxFile? bntx = null;
        if (!info.Shared)
        {
            foreach (string candidate in file.ExternalFiles.Keys)
            {
                ReadOnlyMemory<byte> data = file.ExternalFiles[candidate].Data;
                if (!BntxSharp.BntxFile.IsBntx(data.Span)) continue;
                BntxSharp.BntxFile loaded = BntxSharp.BntxFile.Load(data.Span);
                if (loaded.Textures.Any(t => t.Name == e.Name)) { (key, bntx) = (candidate, loaded); break; }
            }

            if (key is null || bntx is null) throw new InvalidOperationException($"\"{e.Name}\" could not be found in this file's textures.");
        }

        BfresSharp.Model.ExternalFile? external = key is null ? null : file.ExternalFiles[key];
        int at = key is null ? -1 : file.ExternalFiles.IndexOf(key);
        ulong? hash = key is null ? null : file.ExternalFiles.HashOf(at);
        ReadOnlyMemory<byte> before = external?.Data ?? default;
        bool emptied = bntx is not null && bntx.Textures.Count == 1;
        ReadOnlyMemory<byte> after = default;
        if (bntx is not null && !emptied)
        {
            bntx.Textures.RemoveAll(t => t.Name == e.Name);
            after = bntx.Save();
        }

        Action reapply = () =>
        {
            foreach ((BfresSharp.Model.Material.Material material, int slot, _, _) in slots) material.TextureRefs[slot] = "";
            if (key is null || external is null) return;
            if (emptied) file.ExternalFiles.RemoveAt(file.ExternalFiles.IndexOf(key));
            else external.Data = after;
        };
        reapply();
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures.Where(t => t.Name != e.Name)],
            Images = doc.Images?.Where(i => i.Name != e.Name).ToList(),
        };
        foreach (IGrouping<(int Model, int Index), (BfresSharp.Model.Material.Material Material, int Slot, int Model, int Index)> group in slots.GroupBy(s => (s.Model, s.Index)))
        {
            HashSet<int> cleared = [.. group.Select(s => s.Slot)];
            next = ReplaceMaterial(next, group.Key.Model, group.Key.Index, m => m with { Textures = [.. m.Textures.Select((t, i) => cleared.Contains(i) ? t with { Texture = "" } : t)] });
        }

        return (next, () =>
        {
            foreach ((BfresSharp.Model.Material.Material material, int slot, _, _) in slots) material.TextureRefs[slot] = e.Name;
            if (key is null || external is null) return;
            if (emptied) file.ExternalFiles.Insert(Math.Min(at, file.ExternalFiles.Count), key, external, hash);
            external.Data = before;
        }, reapply);
    }

    // The material is read from the game's model it was found in and put at the end of the model's materials under its new name. Its textures are named, not carried, so they resolve from the game as they did there.
    private (ModelDocument, Action, Action) AddMaterialTo(ModelDocument doc, AddMaterial e)
    {
        ResModel model = ModelAt(e.Model);
        string name = e.Name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A material needs a name.");
        if (model.Materials.ContainsKey(name)) throw new InvalidOperationException($"\"{name}\" is already used.");
        byte[]? bytes = readModel?.Invoke(e.File) ?? throw new InvalidOperationException("The game's model files are needed to copy a material; add the romfs folder in Preferences.");
        ResFile source = BfresFile.Read(bytes);
        BfresSharp.Model.Material.Material? material = null;
        foreach (ResModel candidate in source.Models.Values)
            if (candidate.Materials.TryGetValue(e.Key, out BfresSharp.Model.Material.Material? found)) { material = found; break; }
        if (material is null) throw new InvalidOperationException($"{e.Key} is no longer in {e.File}.");
        material.Name = name;
        material.Visible = true;
        int index = model.Materials.Count;
        if (_materialOrder.TryGetValue(e.Model, out List<int>? order)) order.Add(-1);
        model.Materials.Insert(index, name, material);
        return (With(doc, e.Model, m => m with { Materials = [.. m.Materials, BfresImporter.Material(material, null)] }), () =>
        {
            model.Materials.RemoveAt(index);
            order?.RemoveAt(order.Count - 1);
        }, () =>
        {
            model.Materials.Insert(index, name, material);
            order?.Add(-1);
        });
    }

    // The object is drawn with another material of the model; the file's shape holds the material by position.
    private (ModelDocument, Action, Action) SetShapeMaterialOf(ModelDocument doc, SetShapeMaterial e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Shape >= (uint)model.Shapes.Count) throw new InvalidOperationException("That object is not in the file.");
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        BfresSharp.Model.Geometry.Shape shape = model.Shapes.Values[e.Shape];
        int was = shape.MaterialIndex, now = e.Material;
        if (was == now) throw new InvalidOperationException("The object already has that material.");
        if (shape.VertexBufferIndex >= model.VertexBuffers.Count) throw new InvalidOperationException("The object has no vertex data.");
        BfresSharp.Model.Geometry.VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
        int skinWas = shape.VertexSkinCount, skinNow = e.SkinCount < 0 ? skinWas : e.SkinCount;
        if (skinNow != skinWas && (skinNow < skinWas || skinNow > SkinFit.Ceiling(skinWas))) throw new InvalidOperationException($"An object with {skinWas} bones per vertex cannot be given {skinNow}.");
        byte bufferSkinWas = buffer.VertexSkinCount;
        List<(string Name, BfresSharp.Model.Geometry.VertexAttrib Attrib, BfresSharp.Model.Geometry.VertexStream Stream)> made = MakeAttributes(shape, buffer, e.Attributes ?? []);
        Action reapply = () =>
        {
            shape.MaterialIndex = (ushort)now;
            shape.VertexSkinCount = (byte)skinNow;
            if (skinNow != skinWas) buffer.VertexSkinCount = (byte)skinNow;
            foreach (var m in made)
            {
                buffer.Attributes.Add(m.Name, m.Attrib);
                buffer.Streams.Add(m.Stream);
            }
        };
        reapply();
        string[] names = [.. buffer.Attributes.Keys];
        return (With(doc, e.Model, m => m with { Shapes = [.. m.Shapes.Select((s, i) => i == e.Shape ? s with { MaterialIndex = now, SkinCount = skinNow, VertexAttributes = names } : s)] }), () =>
        {
            shape.MaterialIndex = (ushort)was;
            shape.VertexSkinCount = (byte)skinWas;
            buffer.VertexSkinCount = bufferSkinWas;
            for (int i = made.Count - 1; i >= 0; i--)
            {
                buffer.Streams.Remove(made[i].Stream);
                buffer.Attributes.Remove(made[i].Name);
            }
        }, reapply);
    }

    // Points one texture slot of a material at another texture by name; the name need not be in this file (the game finds it in its own folders).
    private (ModelDocument, Action, Action) SetTexture(ModelDocument doc, SetMaterialTexture e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        BfresSharp.Model.Material.Material material = model.Materials.Values[e.Material];
        if ((uint)e.Slot >= (uint)material.TextureRefs.Count) throw new InvalidOperationException("That texture slot is not in the material.");
        string name = e.Texture.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        string was = material.TextureRefs[e.Slot];
        if (was == name) throw new InvalidOperationException("The slot already has that texture.");
        material.TextureRefs[e.Slot] = name;
        return (ReplaceMaterial(doc, e.Model, e.Material, m => m with { Textures = [.. m.Textures.Select((t, i) => i == e.Slot ? t with { Texture = name } : t)] }),
            () => material.TextureRefs[e.Slot] = was, () => material.TextureRefs[e.Slot] = name);
    }

    private (ModelDocument, Action, Action) DeleteMaterialAt(ModelDocument doc, DeleteMaterial e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        int users = model.Shapes.Values.Count(s => s.MaterialIndex == e.Material);
        if (users > 0) throw new InvalidOperationException($"{users} object{(users == 1 ? " uses" : "s use")} this material; delete {(users == 1 ? "it" : "them")} first.");
        if (!_materialOrder.TryGetValue(e.Model, out List<int>? order)) _materialOrder[e.Model] = order = [.. Enumerable.Range(0, model.Materials.Count)];
        string key = model.Materials.Keys[e.Material];
        BfresSharp.Model.Material.Material material = model.Materials.Values[e.Material];
        ulong? hash = model.Materials.HashOf(e.Material);
        int original = order[e.Material];
        Action reapply = () =>
        {
            model.Materials.RemoveAt(e.Material);
            order.RemoveAt(e.Material);
            foreach (BfresSharp.Model.Geometry.Shape shape in model.Shapes.Values)
                if (shape.MaterialIndex > e.Material) shape.MaterialIndex--;
        };
        reapply();
        return (With(doc, e.Model, m => m with
        {
            Materials = [.. m.Materials.Where((_, i) => i != e.Material)],
            Shapes = [.. m.Shapes.Select(s => s.MaterialIndex > e.Material ? s with { MaterialIndex = s.MaterialIndex - 1 } : s)],
        }), () =>
        {
            foreach (BfresSharp.Model.Geometry.Shape shape in model.Shapes.Values)
                if (shape.MaterialIndex >= e.Material) shape.MaterialIndex++;
            model.Materials.Insert(e.Material, key, material, hash);
            order.Insert(e.Material, original);
        }, reapply);
    }

    private (ModelDocument, Action, Action) DeleteBoneAt(ModelDocument doc, DeleteBone e)
    {
        ResModel model = ModelAt(e.Model);
        BfresSharp.Model.Skeleton.Skeleton skeleton = model.Skeleton;
        if ((uint)e.Bone >= (uint)skeleton.Bones.Count) throw new InvalidOperationException("That bone is not in the file.");
        BfresSharp.Model.Skeleton.Bone bone = skeleton.Bones.Values[e.Bone];
        if (skeleton.Bones.Values.Any(b => b.ParentIndex == e.Bone)) throw new InvalidOperationException("This bone has child bones; delete them first.");
        if (model.Shapes.Values.Any(s => s.BoneIndex == e.Bone)) throw new InvalidOperationException("An object is attached to this bone.");
        if (bone.SmoothMatrixIndex >= 0 || bone.RigidMatrixIndex >= 0) throw new InvalidOperationException("Objects are skinned to this bone.");
        string key = skeleton.Bones.Keys[e.Bone];
        ulong? hash = skeleton.Bones.HashOf(e.Bone);
        ushort[] mirrored = skeleton.MirroredBoneIndices;
        List<ushort> matrices = [.. skeleton.MatrixToBoneList];
        Action reapply = () =>
        {
            skeleton.Bones.RemoveAt(e.Bone);
            foreach (BfresSharp.Model.Skeleton.Bone other in skeleton.Bones.Values)
            {
                if (other.ParentIndex > e.Bone) other.ParentIndex--;
                if (other.BillboardIndex > e.Bone) other.BillboardIndex--;
            }

            foreach (BfresSharp.Model.Geometry.Shape shape in model.Shapes.Values)
                if (shape.BoneIndex > e.Bone) shape.BoneIndex--;
            for (int i = 0; i < skeleton.MatrixToBoneList.Count; i++)
                if (skeleton.MatrixToBoneList[i] > e.Bone) skeleton.MatrixToBoneList[i]--;
            if (mirrored.Length > 0)
            {
                List<ushort> next = [.. mirrored];
                next.RemoveAt(Math.Min(e.Bone, next.Count - 1));
                for (int i = 0; i < next.Count; i++) next[i] = next[i] == e.Bone ? (ushort)i : next[i] > e.Bone ? (ushort)(next[i] - 1) : next[i];
                skeleton.MirroredBoneIndices = [.. next];
            }
        };
        reapply();
        return (With(doc, e.Model, m => m with
        {
            Bones = [.. m.Skeleton.Where((_, i) => i != e.Bone).Select(b => b.Parent > e.Bone ? b with { Parent = b.Parent - 1 } : b)],
        }), () =>
        {
            foreach (BfresSharp.Model.Skeleton.Bone other in skeleton.Bones.Values)
            {
                if (other.ParentIndex >= e.Bone) other.ParentIndex++;
                if (other.BillboardIndex >= e.Bone) other.BillboardIndex++;
            }

            foreach (BfresSharp.Model.Geometry.Shape shape in model.Shapes.Values)
                if (shape.BoneIndex >= e.Bone) shape.BoneIndex++;
            skeleton.MatrixToBoneList.Clear();
            skeleton.MatrixToBoneList.AddRange(matrices);
            skeleton.MirroredBoneIndices = mirrored;
            skeleton.Bones.Insert(e.Bone, key, bone, hash);
        }, reapply);
    }

    private static ModelDocument ReplaceShape(ModelDocument doc, int model, int index, string name) =>
        With(doc, model, m => m with { Shapes = [.. m.Shapes.Select((s, i) => i == index ? s with { Name = name } : s)] });

    private static ModelDocument ReplaceMaterial(ModelDocument doc, int model, int index, Func<MaterialData, MaterialData> change) =>
        With(doc, model, m => m with { Materials = [.. m.Materials.Select((x, i) => i == index ? change(x) : x)] });

    private static ModelDocument ReplaceBone(ModelDocument doc, int model, int index, Func<BoneData, BoneData> change) =>
        With(doc, model, m => m with { Bones = [.. m.Skeleton.Select((x, i) => i == index ? change(x) : x)] });

    private static ModelDocument With(ModelDocument doc, int model, Func<ModelData, ModelData> change) =>
        doc with { Models = [.. doc.Models.Select((m, i) => i == model ? change(m) : m)] };
}
