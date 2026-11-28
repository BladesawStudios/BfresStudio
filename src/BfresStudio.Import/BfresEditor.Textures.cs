using BntxSharp;

namespace BfresStudio.Import;

public sealed partial class BfresEditor
{
    // The BNTX among the file's externals that holds the texture of this name.
    private (string Key, BntxFile Bntx) Carrying(string name)
    {
        foreach (string key in file.ExternalFiles.Keys)
        {
            ReadOnlyMemory<byte> data = file.ExternalFiles[key].Data;
            if (!BntxFile.IsBntx(data.Span)) continue;
            BntxFile loaded = BntxFile.Load(data.Span);
            if (loaded.Textures.Any(t => t.Name == name)) return (key, loaded);
        }

        throw new InvalidOperationException($"\"{name}\" could not be found in this file's textures.");
    }

    // The texture is encoded again in the picked format and takes its own place in its BNTX and in the list.
    private (ModelDocument, Action, Action) SetFormatOf(ModelDocument doc, SetTextureFormat e)
    {
        TextureInfo info = doc.Textures.FirstOrDefault(t => t.Name == e.Name) ?? throw new InvalidOperationException($"\"{e.Name}\" is not a texture of this file.");
        if (info.Stored is not { } stored) throw new InvalidOperationException($"The format of \"{e.Name}\" cannot be changed here.");
        (string key, BntxFile bntx) = Carrying(e.Name);
        BntxTexture texture = bntx.Textures.First(t => t.Name == e.Name);
        TextureSource source;
        try
        {
            source = info.Source ?? TextureBaker.SourceOf(texture, stored);
            TexturePlan plan = Wanted(source, e);
            if (plan.Target == source.Plan.Target) throw new InvalidOperationException("The texture is already stored that way.");
            TextureBaker.BakeInto(texture, plan, source.Rgba, source.Width, source.Height);
            source = source with { Plan = plan, WriteGameFile = true };
        }
        catch (NotSupportedException refused)
        {
            throw new InvalidOperationException($"\"{e.Name}\" could not be stored that way: {refused.Message}", refused);
        }

        BfresSharp.Model.ExternalFile external = file.ExternalFiles[key];
        ReadOnlyMemory<byte> before = external.Data, after = bntx.Save();
        external.Data = after;
        TextureImage? image = TextureLoader.Decode(texture);
        ModelDocument next = doc with
        {
            Textures = [.. doc.Textures.Select(t => t.Name == e.Name ? TextureLoader.Describe(texture) with { Source = source } : t)],
            Images = [.. (doc.Images ?? []).Where(i => i.Name != e.Name), .. image is null ? Array.Empty<TextureImage>() : [image]],
        };
        return (next, () => external.Data = before, () => external.Data = after);
    }

    private static TexturePlan Wanted(TextureSource source, SetTextureFormat e)
    {
        if (e.Format is { } format) return FormatChoices.Apply(source.Base, e.Name, format, PictureTraitsReader.Measure(source.Rgba, source.Width, source.Height));
        return source.HasAutomatic ? source.Base : throw new InvalidOperationException($"\"{e.Name}\" was not added from a picture, so there is no automatic choice for it.");
    }
}
