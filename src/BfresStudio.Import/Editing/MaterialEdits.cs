using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using static BfresStudio.Import.DocumentChanges;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

/// <summary>Copies materials in from the game's models, deletes them, sets their textures and picks which one an object is drawn with.</summary>
/// <remarks>A copied material is read from the game's model it was found in. Its textures are named, not carried, so they resolve from the game as they did there.</remarks>
internal sealed class MaterialEdits(EditedFile edited, Func<string, byte[]?>? readModel)
{
    private Material FromGame(string path, string key)
    {
        byte[] bytes = readModel?.Invoke(path) ?? throw new InvalidOperationException("The game's model files are needed to copy a material; add the romfs folder in Preferences.");
        ResFile source = BfresFile.Read(bytes);
        foreach (ResModel candidate in source.Models.Values)
            if (candidate.Materials.TryGetValue(key, out Material? found)) return found;
        throw new InvalidOperationException($"{key} is no longer in {path}.");
    }

    private MaterialData Copied(Material material, string path, string key) => BfresImporter.Material(material, edited.Names) with { Source = $"{path}|{key}" };

    // The copy goes at the end of the model's materials under its new name.
    public FileChange Add(ModelDocument doc, AddMaterial e)
    {
        ResModel model = edited.ModelAt(e.Model);
        string name = e.Name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A material needs a name.");
        if (model.Materials.ContainsKey(name)) throw new InvalidOperationException($"\"{name}\" is already used.");
        Material material = FromGame(e.File, e.Key);
        material.Name = name;
        material.Visible = true;
        int index = model.Materials.Count;
        List<int>? order = edited.KeptMaterialOrder(e.Model);
        order?.Add(-1);
        model.Materials.Insert(index, name, material);
        MaterialData data = Copied(material, e.File, e.Key) with { Name = name };
        return new(With(doc, e.Model, m => m with { Materials = [.. m.Materials, data] }), () =>
        {
            model.Materials.RemoveAt(index);
            order?.RemoveAt(order.Count - 1);
        }, () =>
        {
            model.Materials.Insert(index, name, material);
            order?.Add(-1);
        });
    }

    // The copy takes the entry of the old material (its position, key, name and visible bit), so the objects and anything that names it find the new one.
    public FileChange Replace(ModelDocument doc, ReplaceMaterialWith e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        Shape[] users = [.. model.Shapes.Values.Where(s => s.MaterialIndex == e.Material)];
        if (users.Any(s => s.VertexBufferIndex >= model.VertexBuffers.Count)) throw new InvalidOperationException("An object that uses the material has no vertex data.");
        Material material = FromGame(e.File, e.Key), old = model.Materials.Values[e.Material];
        MaterialData was = doc.Models[e.Model].Materials[e.Material];
        Port(was, material);
        material.Name = old.Name;
        material.Visible = old.Visible;
        Action<bool> swap = Swapper(model, e.Model, e.Material, material);
        List<VertexFitting> fits = [.. users.Select(s => VertexFitting.Of(model, s, e.SkinCounts is null ? -1 : SkinFit.Target(e.SkinCounts, s.VertexSkinCount) ?? -1, e.Attributes ?? []))];
        swap(true);
        MaterialData data = Copied(material, e.File, e.Key) with { Name = was.Name };
        ModelDocument next = With(doc, e.Model, m => m with
        {
            Materials = [.. m.Materials.Select((x, i) => i == e.Material ? data : x)],
            Shapes = [.. m.Shapes.Select((s, i) => fits.Find(f => f.Shape == model.Shapes.Values[i]) is { } fit ? s with { SkinCount = fit.SkinCount, VertexAttributes = fit.Attributes } : s)],
        });
        return new(next, () =>
        {
            for (int i = fits.Count - 1; i >= 0; i--) fits[i].Revert();
            swap(false);
        }, () =>
        {
            swap(true);
            foreach (VertexFitting fit in fits) fit.Reapply();
        });
    }

    // Binds the textures of the replaced material to the samplers of the new one that take them.
    private void Port(MaterialData old, Material material)
    {
        TexturePort port = TexturePort.Plan(old.Textures, [.. BfresImporter.Material(material, edited.Names).Textures.Select(t => t.Sampler)]);
        for (int slot = 0; slot < port.Textures.Count; slot++)
            if (port.Textures[slot] is { } texture) material.TextureRefs[slot] = texture;
    }

    // Puts the new material in the entry (true) or the old one back (false), under the entry's own key and hash; the position no longer counts as one of the opened file's while it holds the new one.
    private Action<bool> Swapper(ResModel model, int modelIndex, int index, Material material)
    {
        Material old = model.Materials.Values[index];
        string key = model.Materials.Keys[index];
        ulong? hash = model.Materials.HashOf(index);
        List<int> order = edited.MaterialOrder(modelIndex);
        int original = order[index];
        return forward =>
        {
            model.Materials.RemoveAt(index);
            model.Materials.Insert(index, key, forward ? material : old, hash);
            order[index] = forward ? -1 : original;
        };
    }

    public FileChange Delete(ModelDocument doc, DeleteMaterial e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        int users = model.Shapes.Values.Count(s => s.MaterialIndex == e.Material);
        if (users > 0) throw new InvalidOperationException($"{users} object{(users == 1 ? " uses" : "s use")} this material; delete {(users == 1 ? "it" : "them")} first.");
        List<int> order = edited.MaterialOrder(e.Model);
        string key = model.Materials.Keys[e.Material];
        Material material = model.Materials.Values[e.Material];
        ulong? hash = model.Materials.HashOf(e.Material);
        int original = order[e.Material];
        Action reapply = () =>
        {
            model.Materials.RemoveAt(e.Material);
            order.RemoveAt(e.Material);
            foreach (Shape shape in model.Shapes.Values)
                if (shape.MaterialIndex > e.Material) shape.MaterialIndex--;
        };
        reapply();
        return new(With(doc, e.Model, m => m with
        {
            Materials = [.. m.Materials.Where((_, i) => i != e.Material)],
            Shapes = [.. m.Shapes.Select(s => s.MaterialIndex > e.Material ? s with { MaterialIndex = s.MaterialIndex - 1 } : s)],
        }), () =>
        {
            foreach (Shape shape in model.Shapes.Values)
                if (shape.MaterialIndex >= e.Material) shape.MaterialIndex++;
            model.Materials.Insert(e.Material, key, material, hash);
            order.Insert(e.Material, original);
        }, reapply);
    }

    // Points one texture slot of a material at another texture by name; the name need not be in this file (the game finds it in its own folders).
    public FileChange SetTexture(ModelDocument doc, SetMaterialTexture e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        Material material = model.Materials.Values[e.Material];
        if ((uint)e.Slot >= (uint)material.TextureRefs.Count) throw new InvalidOperationException("That texture slot is not in the material.");
        string name = e.Texture.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        string was = material.TextureRefs[e.Slot];
        if (was == name) throw new InvalidOperationException("The slot already has that texture.");
        material.TextureRefs[e.Slot] = name;
        return new(ReplaceMaterial(doc, e.Model, e.Material, m => m with { Textures = [.. m.Textures.Select((t, i) => i == e.Slot ? t with { Texture = name } : t)] }),
            () => material.TextureRefs[e.Slot] = was, () => material.TextureRefs[e.Slot] = name);
    }

    // The object is drawn with another material of the model; the file's shape holds the material by position.
    public FileChange SetOnShape(ModelDocument doc, SetShapeMaterial e)
    {
        ResModel model = edited.ModelAt(e.Model);
        if ((uint)e.Shape >= (uint)model.Shapes.Count) throw new InvalidOperationException("That object is not in the file.");
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        Shape shape = model.Shapes.Values[e.Shape];
        int was = shape.MaterialIndex, now = e.Material;
        if (was == now) throw new InvalidOperationException("The object already has that material.");
        VertexFitting fit = VertexFitting.Of(model, shape, e.SkinCount, e.Attributes ?? []);
        shape.MaterialIndex = (ushort)now;
        return new(With(doc, e.Model, m => m with { Shapes = [.. m.Shapes.Select((s, i) => i == e.Shape ? s with { MaterialIndex = now, SkinCount = fit.SkinCount, VertexAttributes = fit.Attributes } : s)] }), () =>
        {
            shape.MaterialIndex = (ushort)was;
            fit.Revert();
        }, () =>
        {
            shape.MaterialIndex = (ushort)now;
            fit.Reapply();
        });
    }
}
