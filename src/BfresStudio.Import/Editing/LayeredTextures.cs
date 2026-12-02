using BntxSharp;
using TexSharp;
using TxtgSharp;
using static BfresStudio.Import.DocumentChanges;

namespace BfresStudio.Import;

/// <summary>Makes arrays, cube maps and volumes of texture from pictures.</summary>
/// <remarks>
/// The result is a texture file of the game, held for the save to write: a TXTG for an array in Tears of the Kingdom, a BNTX otherwise. Every layer is encoded with one plan, so they share a size, format and mip
/// count. A volume has one mip level, as its slices cannot be averaged into smaller ones.
/// </remarks>
internal sealed class LayeredTextures
{
    public FileChange Add(ModelDocument doc, AddLayeredTexture e)
    {
        string name = e.Name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("A texture needs a name.");
        if (doc.Textures.Any(t => t.Name == name)) throw new InvalidOperationException($"\"{name}\" is already a texture of this file.");
        int wanted = e.Kind == LayeredKind.Cube ? 6 : 2;
        if (e.Kind == LayeredKind.Cube ? e.Layers.Count != 6 : e.Layers.Count < wanted) throw new InvalidOperationException(e.Kind == LayeredKind.Cube ? "A cube map needs six pictures." : "It needs at least two pictures.");
        if (e.Layers.Any(l => l.Length != e.Width * e.Height * 4)) throw new InvalidOperationException("The pictures must all be the same size.");
        TexturePlan plan = e.Kind == LayeredKind.Volume ? e.Plan with { Mips = 1 } : e.Plan;
        try
        {
            bool txtg = e.Game == TextureGame.Totk && e.Kind == LayeredKind.Array;
            byte[] bytes = txtg ? Txtg(plan, e) : Bntx(name, plan, e);
            (TextureInfo info, TextureImage? image) = txtg ? TextureLoader.DecodeTxtg(name, bytes)!.Value : Described(name, bytes);
            info = info with { Original = null, Held = bytes };
            ModelDocument next = doc with
            {
                Textures = [.. doc.Textures, info],
                Images = [.. doc.Images ?? [], .. image is null ? Array.Empty<TextureImage>() : [image]],
            };
            return new(next, () => { }, () => { });
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"\"{name}\" could not be made: {refused.Message}", refused);
        }
    }

    private static (TextureInfo, TextureImage?) Described(string name, byte[] bytes)
    {
        BntxTexture texture = BntxFile.Load(bytes).Textures.First(t => t.Name == name);
        return (TextureLoader.Describe(texture, shared: true), LayerImages.First(texture));
    }

    private static byte[] Bntx(string name, TexturePlan plan, AddLayeredTexture e)
    {
        BntxTexture texture = TextureBaker.Bake(name, plan, e.Layers[0], e.Width, e.Height);
        List<DdsImage> pictures = [.. e.Layers.Select(l => TextureBaker.Encode(plan, l, e.Width, e.Height).Image)];
        if (e.Kind == LayeredKind.Volume)
        {
            (texture.Depth, texture.Dim, texture.SurfaceDim) = (pictures.Count, Dim.Dim3D, SurfaceDim.Dim3D);
            texture.Data = new byte[texture.ArraySliceStride];
            texture.SetDeswizzledData(pictures.SelectMany(p => p.Mips[0]).ToArray());
        }
        else
        {
            (texture.ArrayLength, texture.SurfaceDim) = (pictures.Count, e.Kind == LayeredKind.Cube ? SurfaceDim.DimCube : SurfaceDim.Dim2DArray);
            texture.Data = new byte[texture.ArraySliceStride * pictures.Count];
            for (int layer = 0; layer < pictures.Count; layer++)
                for (int level = 0; level < pictures[layer].Mips.Count; level++) texture.SetDeswizzledData(pictures[layer].Mips[level], level, layer);
        }

        BntxFile file = new() { Name = name };
        file.Textures.Add(texture);
        return file.Save();
    }

    // The first layer makes the file, and the others join it.
    private static byte[] Txtg(TexturePlan plan, AddLayeredTexture e)
    {
        TxtgFile first = TxtgFile.FromBytes(TextureExport.Txtg(plan, e.Layers[0], e.Width, e.Height));
        List<TxtgSurfaceData> surfaces = [];
        for (int layer = 0; layer < e.Layers.Count; layer++)
            surfaces.AddRange(TextureBaker.Encode(plan, e.Layers[layer], e.Width, e.Height).Image.Mips.Select((data, mip) => new TxtgSurfaceData(layer, mip, data)));
        return TxtgFile.CreateFrom(first, first.Width, first.Height, first.Format, surfaces, first.BlockInfo, first.RawFormatCode).ToBytes();
    }
}
