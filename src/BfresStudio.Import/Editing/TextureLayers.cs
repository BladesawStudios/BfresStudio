using BfresSharp.Model;
using BntxSharp;
using TexSharp;
using TxtgSharp;

namespace BfresStudio.Import;

/// <summary>Shows and replaces the layers of array textures.</summary>
/// <remarks>
/// A texture the file carries changes in its BNTX. A game texture is held as the whole texture file with the layer changed (a BNTX, or a TXTG for Tears of the Kingdom), which the save writes as it is. The
/// picture is resized and encoded to the texture's own size and format, with the mip levels it has; the texture's channel mapping is left alone, so a packed map's picture is its stored channels.
/// </remarks>
internal sealed class TextureLayers(EditedFile edited, TextureEdits textures)
{
    public ShadedFrame? Picture(ModelDocument doc, string name, int layer)
    {
        if (doc.Textures.FirstOrDefault(t => t.Name == name) is not { } info || !info.Layered || layer < 0 || layer >= info.ArrayLength) return null;
        try
        {
            if (!info.Shared)
            {
                BntxTexture texture = textures.Carrying(name).Bntx.Textures.First(t => t.Name == name);
                return new ShadedFrame(texture.Width, texture.Height, texture.Render(0, layer));
            }

            byte[] file = GameTexture.Bytes(info);
            if (BntxFile.IsBntx(file))
            {
                BntxTexture texture = GameTexture.In(file, name);
                return new ShadedFrame(texture.Width, texture.Height, texture.Render(0, layer));
            }

            TxtgFile txtg = TxtgFile.FromBytes(file);
            return new ShadedFrame(txtg.Width, txtg.Height, txtg.Render(layer));
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    public FileChange Replace(ModelDocument doc, ReplaceTextureLayer e)
    {
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        if (!info.Layered) throw new InvalidOperationException($"\"{e.Name}\" has no layers.");
        if (e.Layer < 0 || e.Layer >= info.ArrayLength) throw new InvalidOperationException($"\"{e.Name}\" has layers 0 to {info.ArrayLength - 1}.");
        DdsImage picture = new(e.Width, e.Height, TextureFormat.Rgba8, [e.Rgba]);
        try
        {
            return info.Shared ? Held(doc, info, e, picture) : Carried(doc, e, picture);
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"Layer {e.Layer} of \"{e.Name}\" could not be replaced: {refused.Message}", refused);
        }
        catch (ArgumentException refused)
        {
            throw new InvalidOperationException($"Layer {e.Layer} of \"{e.Name}\" could not be replaced: {refused.Message}", refused);
        }
    }

    // The BNTX the file carries it in is changed.
    private FileChange Carried(ModelDocument doc, ReplaceTextureLayer e, DdsImage picture)
    {
        (string key, BntxFile bntx) = textures.Carrying(e.Name);
        ExternalFile external = edited.File.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data;
        bntx.Textures.First(t => t.Name == e.Name).ReplaceLayerFromDds(picture, e.Layer);
        ReadOnlyMemory<byte> after = bntx.Save();
        external.Data = after;
        return new(doc with { }, () => external.Data = before, () => external.Data = after);
    }

    // The texture file of the game is read, changed and held for the save.
    private static FileChange Held(ModelDocument doc, TextureInfo info, ReplaceTextureLayer e, DdsImage picture)
    {
        byte[] file = GameTexture.Bytes(info), bytes;
        if (BntxFile.IsBntx(file))
        {
            BntxFile bntx = BntxFile.Load(file);
            BntxTexture texture = bntx.Textures.FirstOrDefault(t => t.Name == e.Name) ?? (bntx.Textures.Count == 1 ? bntx.Textures[0] : throw new InvalidDataException($"\"{e.Name}\" is not in its texture file."));
            texture.ReplaceLayerFromDds(picture, e.Layer);
            bytes = bntx.Save();
        }
        else
        {
            TxtgFile txtg = TxtgFile.FromBytes(file);
            txtg.ReplaceLayerFromDds(picture, e.Layer);
            bytes = txtg.ToBytes();
        }

        return new(doc with { Textures = [.. doc.Textures.Select(t => t.Name == e.Name ? t with { Held = bytes } : t)] }, () => { }, () => { });
    }
}
