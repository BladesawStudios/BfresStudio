using BfresStudio.Rendering;

namespace BfresStudio.UI;

/// <summary>Picks a layer of an array texture and shows its picture.</summary>
/// <remarks>The picture is read from the file when the layer, the texture or the document changes, and kept until then. The layer starts again at the first when another texture is picked.</remarks>
internal sealed class TextureLayerPreview(StudioState state)
{
    private string? _of;
    private (ModelDocument Document, string Name, int Layer, ShadedFrame? Frame)? _read;

    public int Layer(TextureInfo texture)
    {
        if (_of != texture.Name) (_of, state.SelectedLayer) = (texture.Name, 0);
        return state.SelectedLayer = Math.Clamp(state.SelectedLayer, 0, texture.Steps - 1);
    }

    public void Slider(TextureInfo texture)
    {
        float layer = Layer(texture);
        if (Props.Slider($"{(texture.Depth > 1 ? "Slice" : "Layer")} (of {texture.Steps})", ref layer, 0, texture.Steps - 1, "%.0f")) state.SelectedLayer = (int)MathF.Round(layer);
    }

    // 0 when the layer cannot be read.
    public uint Handle(ModelDocument document, TextureInfo texture, ViewportRenderer renderer)
    {
        int layer = Layer(texture);
        if (_read is not { } known || !ReferenceEquals(known.Document, document) || known.Name != texture.Name || known.Layer != layer)
            _read = known = (document, texture.Name, layer, document.Editor?.LayerPicture(document, texture.Name, layer));
        return known.Frame is { } frame ? renderer.Images.Get(frame) : 0;
    }
}
