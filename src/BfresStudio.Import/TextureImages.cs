using BfresSharp;
using BfresSharp.Model;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Writes a model's textures as ordinary image files.</summary>
/// <remarks>Textures the file carries are read from it, and the listed ones it does not from their <see cref="GameTexture"/> files. Arrays, cubes and volumes are skipped and reported.</remarks>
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
                try { made.Add((texture.Name, One(texture, kind))); }
                catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidDataException or IndexOutOfRangeException) { skipped?.Add($"{texture.Name}: {e.Message}"); }
            }
        }

        foreach (TextureInfo texture in (listed ?? []).Where(GameTexture.Readable))
        {
            if ((names is not null && !names.Contains(texture.Name)) || !seen.Add(texture.Name)) continue;
            try { made.Add((texture.Name, GameTexture.Image(texture, kind))); }
            catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidDataException or IndexOutOfRangeException) { skipped?.Add($"{texture.Name}: {e.Message}"); }
        }

        if (names is not null && skipped is not null)
            foreach (string name in names.Where(n => !seen.Contains(n))) skipped.Add($"{name}: there is nothing to read it from");
        return made;
    }

    public static byte[] One(BntxTexture texture, ImageFileKind kind) => kind switch
    {
        ImageFileKind.Png => texture.ToPng(),
        ImageFileKind.PngStored => TexSharp.PngWriter.Encode(texture.ToRgba8(), texture.Width, texture.Height),
        _ => texture.ToDds().ToBytes(),
    };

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
