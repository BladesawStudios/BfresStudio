using static BfresStudio.Import.DocumentChanges;

namespace BfresStudio.Import;

/// <summary>Chooses which layer of an array, or slice of a volume, the viewport shows on a material's texture slot.</summary>
/// <remarks>The file is not touched. The picture of the layer is read once and kept in the document under the name <see cref="MaterialTexture.Shown"/> gives.</remarks>
internal sealed class SlotLayers(TextureLayers layers)
{
    public FileChange Set(ModelDocument doc, SetSlotLayer e)
    {
        MaterialData material = doc.Models[e.Model].Materials[e.Material];
        if ((uint)e.Slot >= (uint)material.Textures.Count) throw new InvalidOperationException("That texture slot is not in the material.");
        MaterialTexture slot = material.Textures[e.Slot];
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == slot.Texture) ?? throw new InvalidOperationException($"\"{slot.Texture}\" is not a texture of this file.");
        if (e.Layer < 0 || e.Layer >= info.Steps) throw new InvalidOperationException($"\"{info.Name}\" has {info.Steps} layers, 0 to {info.Steps - 1}.");
        if (e.Layer == slot.Layer) throw new InvalidOperationException("The slot already shows that layer.");
        string shown = (slot with { Layer = e.Layer }).Shown;
        ModelDocument next = doc;
        if (e.Layer > 0 && doc.Images?.Any(i => i.Name == shown) != true)
        {
            ShadedFrame frame = layers.Picture(doc, info.Name, e.Layer) ?? throw new InvalidOperationException($"Layer {e.Layer} of \"{info.Name}\" cannot be shown.");
            next = doc with { Images = [.. doc.Images ?? [], LayerImages.Image(shown, frame)] };
        }

        next = ReplaceMaterial(next, e.Model, e.Material, m => m with { Textures = [.. m.Textures.Select((t, i) => i == e.Slot ? t with { Layer = e.Layer } : t)] });
        return new(next, () => { }, () => { });
    }
}
