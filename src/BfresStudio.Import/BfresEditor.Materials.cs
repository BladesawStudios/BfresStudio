using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Switch.Clusters;
using Material = BfresSharp.Model.Material.Material;

namespace BfresStudio.Import;

// Materials copied in from the game's models, and which objects are drawn with them.
public sealed partial class BfresEditor
{
    // The material is read from the game's model it was found in. Its textures are named, not carried, so they resolve from the game as they did there.
    private Material FromGame(string path, string key)
    {
        byte[] bytes = readModel?.Invoke(path) ?? throw new InvalidOperationException("The game's model files are needed to copy a material; add the romfs folder in Preferences.");
        ResFile source = BfresFile.Read(bytes);
        foreach (ResModel candidate in source.Models.Values)
            if (candidate.Materials.TryGetValue(key, out Material? found)) return found;
        throw new InvalidOperationException($"{key} is no longer in {path}.");
    }

    private MaterialData Copied(Material material, string path, string key) => BfresImporter.Material(material, names) with { Source = $"{path}|{key}" };

    // The copy goes at the end of the model's materials under its new name.
    private (ModelDocument, Action, Action) AddMaterialTo(ModelDocument doc, AddMaterial e)
    {
        ResModel model = ModelAt(e.Model);
        string name = e.Name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A material needs a name.");
        if (model.Materials.ContainsKey(name)) throw new InvalidOperationException($"\"{name}\" is already used.");
        Material material = FromGame(e.File, e.Key);
        material.Name = name;
        material.Visible = true;
        int index = model.Materials.Count;
        if (_materialOrder.TryGetValue(e.Model, out List<int>? order)) order.Add(-1);
        model.Materials.Insert(index, name, material);
        MaterialData data = Copied(material, e.File, e.Key) with { Name = name };
        return (With(doc, e.Model, m => m with { Materials = [.. m.Materials, data] }), () =>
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
    private (ModelDocument, Action, Action) ReplaceMaterialOf(ModelDocument doc, ReplaceMaterialWith e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        Shape[] users = [.. model.Shapes.Values.Where(s => s.MaterialIndex == e.Material)];
        if (users.Any(s => s.VertexBufferIndex >= model.VertexBuffers.Count)) throw new InvalidOperationException("An object that uses the material has no vertex data.");
        Material material = FromGame(e.File, e.Key), old = model.Materials.Values[e.Material];
        MaterialData was = doc.Models[e.Model].Materials[e.Material];
        Port(was, material);
        material.Name = old.Name;
        material.Visible = old.Visible;
        Action<bool> swap = Swapper(model, e.Model, e.Material, material);
        List<Fitting> fits = [.. users.Select(s => Fit(model, s, e.SkinCounts is null ? -1 : SkinFit.Target(e.SkinCounts, s.VertexSkinCount) ?? -1, e.Attributes ?? []))];
        swap(true);
        MaterialData data = Copied(material, e.File, e.Key) with { Name = was.Name };
        ModelDocument next = With(doc, e.Model, m => m with
        {
            Materials = [.. m.Materials.Select((x, i) => i == e.Material ? data : x)],
            Shapes = [.. m.Shapes.Select((s, i) => fits.Find(f => f.Shape == model.Shapes.Values[i]) is { } fit ? s with { SkinCount = fit.SkinCount, VertexAttributes = fit.Attributes } : s)],
        });
        return (next, () =>
        {
            for (int i = fits.Count - 1; i >= 0; i--) fits[i].Revert();
            swap(false);
        }, () =>
        {
            swap(true);
            foreach (Fitting fit in fits) fit.Reapply();
        });
    }

    // Binds the textures of the replaced material to the samplers of the new one that take them.
    private void Port(MaterialData old, Material material)
    {
        TexturePort port = TexturePort.Plan(old.Textures, [.. BfresImporter.Material(material, names).Textures.Select(t => t.Sampler)]);
        for (int slot = 0; slot < port.Textures.Count; slot++)
            if (port.Textures[slot] is { } texture) material.TextureRefs[slot] = texture;
    }

    // Puts the new material in the entry (true) or the old one back (false), under the entry's own key and hash; the position no longer counts as one of the opened file's while it holds the new one.
    private Action<bool> Swapper(ResModel model, int modelIndex, int index, Material material)
    {
        Material old = model.Materials.Values[index];
        string key = model.Materials.Keys[index];
        ulong? hash = model.Materials.HashOf(index);
        if (!_materialOrder.TryGetValue(modelIndex, out List<int>? order)) _materialOrder[modelIndex] = order = [.. Enumerable.Range(0, model.Materials.Count)];
        int original = order[index];
        return forward =>
        {
            model.Materials.RemoveAt(index);
            model.Materials.Insert(index, key, forward ? material : old, hash);
            order[index] = forward ? -1 : original;
        };
    }

    // The object is drawn with another material of the model; the file's shape holds the material by position.
    private (ModelDocument, Action, Action) SetShapeMaterialOf(ModelDocument doc, SetShapeMaterial e)
    {
        ResModel model = ModelAt(e.Model);
        if ((uint)e.Shape >= (uint)model.Shapes.Count) throw new InvalidOperationException("That object is not in the file.");
        if ((uint)e.Material >= (uint)model.Materials.Count) throw new InvalidOperationException("That material is not in the file.");
        Shape shape = model.Shapes.Values[e.Shape];
        int was = shape.MaterialIndex, now = e.Material;
        if (was == now) throw new InvalidOperationException("The object already has that material.");
        Fitting fit = Fit(model, shape, e.SkinCount, e.Attributes ?? []);
        shape.MaterialIndex = (ushort)now;
        return (With(doc, e.Model, m => m with { Shapes = [.. m.Shapes.Select((s, i) => i == e.Shape ? s with { MaterialIndex = now, SkinCount = fit.SkinCount, VertexAttributes = fit.Attributes } : s)] }), () =>
        {
            shape.MaterialIndex = (ushort)was;
            fit.Revert();
        }, () =>
        {
            shape.MaterialIndex = (ushort)now;
            fit.Reapply();
        });
    }

    // What was done to an object's vertex data to suit a material: what it has now, and the steps back and forward.
    private sealed record Fitting(Shape Shape, int SkinCount, string[] Attributes, Action Revert, Action Reapply);

    // Raises the object's skin count to the one asked for (-1 keeps it) and makes the vertex data a material reads that it lacks. The change is made at once.
    private static Fitting Fit(ResModel model, Shape shape, int skin, IEnumerable<string> read)
    {
        if (shape.Cluster is { } cluster) return Unfitted(shape, cluster, skin, read);
        if (shape.VertexBufferIndex >= model.VertexBuffers.Count) throw new InvalidOperationException("The object has no vertex data.");
        VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
        int skinWas = shape.VertexSkinCount, skinNow = skin < 0 ? skinWas : skin;
        if (skinNow != skinWas && (skinNow < skinWas || skinNow > SkinFit.Ceiling(skinWas))) throw new InvalidOperationException($"An object with {skinWas} bones per vertex cannot be given {skinNow}.");
        byte bufferSkinWas = buffer.VertexSkinCount;
        List<(string Name, VertexAttrib Attrib, VertexStream Stream)> made = MakeAttributes(shape, buffer, read);
        Action reapply = () =>
        {
            shape.VertexSkinCount = (byte)skinNow;
            if (skinNow != skinWas) buffer.VertexSkinCount = (byte)skinNow;
            foreach (var m in made)
            {
                buffer.Attributes.Add(m.Name, m.Attrib);
                buffer.Streams.Add(m.Stream);
            }
        };
        reapply();
        return new Fitting(shape, skinNow, [.. buffer.Attributes.Keys], () =>
        {
            shape.VertexSkinCount = (byte)skinWas;
            buffer.VertexSkinCount = bufferSkinWas;
            for (int i = made.Count - 1; i >= 0; i--)
            {
                buffer.Streams.Remove(made[i].Stream);
                buffer.Attributes.Remove(made[i].Name);
            }
        }, reapply);
    }

    // A clustered object's vertex data is packed in its block, which the studio does not write, so it takes only a material that needs nothing added to it.
    private static Fitting Unfitted(Shape shape, ClusterMesh cluster, int skin, IEnumerable<string> read)
    {
        string[] has = [.. ClusterBuffers.Unpack(cluster).Buffer.Attributes.Keys];
        string cannot = $"{shape.Name} is a clustered object, whose vertex data the studio cannot change";
        if (skin >= 0 && skin != shape.VertexSkinCount) throw new InvalidOperationException($"{cannot}, so it cannot be skinned. Import a model to replace the object.");
        IReadOnlyList<string> lacking = VertexAttributes.Missing(read, has);
        if (lacking.Count > 0) throw new InvalidOperationException($"{cannot}, and the material reads {string.Join(", ", lacking)}, which it lacks. Import a model to replace the object.");
        return new Fitting(shape, shape.VertexSkinCount, has, () => { }, () => { });
    }
}
