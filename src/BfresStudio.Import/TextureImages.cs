using BfresSharp;
using BfresSharp.Model;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Writes a model's textures as ordinary image files.</summary>
/// <remarks>Textures the file carries are read from it, and the listed ones it does not from their <see cref="GameTexture"/> files. An array is written as one picture for each layer, named with the layer's number; volumes are skipped and reported.</remarks>
public static class TextureImages
{
    public static string Extension(ImageFileKind kind) => kind == ImageFileKind.Dds ? ".dds" : ".png";

    // Returns the requested textures that failed, each with why.
    public static List<(string Name, byte[] Bytes)> Make(byte[] bfres, IReadOnlySet<string>? names, ImageFileKind kind, List<string>? skipped = null, IReadOnlyList<TextureInfo>? listed = null)
    {
        ResFile file = BfresFile.Read(bfres);
        List<(string, byte[])> made = [];
        HashSet<string> seen = [];
        foreach (var external in file.ExternalFiles)
        {
            if (!BntxFile.IsBntx(external.Value.Data.Span)) continue;
            foreach (BntxTexture texture in BntxFile.Load(external.Value.Data.Span).Textures)
            {
                if ((names is not null && !names.Contains(texture.Name)) || !seen.Add(texture.Name)) continue;
                try { made.AddRange(Layers(texture.Name, texture.ArrayLength, texture.Depth, layer => One(texture, kind, layer))); }
                catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidDataException or IndexOutOfRangeException) { skipped?.Add($"{texture.Name}: {e.Message}"); }
            }
        }

        foreach (TextureInfo texture in (listed ?? []).Where(GameTexture.Readable))
        {
            if ((names is not null && !names.Contains(texture.Name)) || !seen.Add(texture.Name)) continue;
            try { made.AddRange(Layers(texture.Name, texture.ArrayLength, texture.Depth, layer => GameTexture.Image(texture, kind, layer))); }
            catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidDataException or IndexOutOfRangeException) { skipped?.Add($"{texture.Name}: {e.Message}"); }
        }

        if (names is not null && skipped is not null)
            foreach (string name in names.Where(n => !seen.Contains(n))) skipped.Add($"{name}: there is nothing to read it from");
        return made;
    }

    public static byte[] One(BntxTexture texture, ImageFileKind kind, int layer = 0) => kind switch
    {
        ImageFileKind.Png => texture.ToPng(0, layer),
        ImageFileKind.PngStored => TexSharp.PngWriter.Encode(texture.ToRgba8(0, layer), texture.Width, texture.Height),
        _ => texture.ToDds(layer).ToBytes(),
    };

    // A texture of one layer is one picture under its own name.
    private static IEnumerable<(string, byte[])> Layers(string name, int layers, int depth, Func<int, byte[]> make)
    {
        if (layers <= 1 || depth > 1)
        {
            yield return (name, make(0));
            yield break;
        }

        for (int layer = 0; layer < layers; layer++) yield return ($"{name}_layer{layer}", make(layer));
    }

    // Characters a file name can't hold become underscores.
    public static List<string> Write(byte[] bfres, IReadOnlySet<string>? names, ImageFileKind kind, string folder, List<string>? skipped = null, IReadOnlyList<TextureInfo>? listed = null)
    {
        Directory.CreateDirectory(folder);
        List<string> paths = [];
        char[] bad = Path.GetInvalidFileNameChars();
        foreach ((string name, byte[] bytes) in Make(bfres, names, kind, skipped, listed))
        {
            string path = Path.Combine(folder, string.Concat(name.Select(c => bad.Contains(c) ? '_' : c)) + Extension(kind));
            File.WriteAllBytes(path, bytes);
            paths.Add(path);
        }

        return paths;
    }
}
