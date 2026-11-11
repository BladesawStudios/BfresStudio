using BfresSharp;
using BfresSharp.Model;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Writes the textures a BFRES file carries as ordinary image files.</summary>
/// <remarks>Only textures embedded in the file are written; those the game keeps in its own Tex folders are not part of the file. Arrays, cubes and volumes are skipped and reported.</remarks>
public static class TextureImages
{
    public static string Extension(ImageFileKind kind) => kind == ImageFileKind.Dds ? ".dds" : ".png";

    /// <summary>The file's textures by name (all of them when <paramref name="names"/> is null), as the bytes of an image file each.</summary>
    /// <param name="skipped">The names of textures that were asked for and could not be written, each with why.</param>
    public static List<(string Name, byte[] Bytes)> Make(byte[] bfres, IReadOnlySet<string>? names, ImageFileKind kind, List<string>? skipped = null)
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

        if (names is not null && skipped is not null)
            foreach (string name in names.Where(n => !seen.Contains(n))) skipped.Add($"{name}: not stored in this file");
        return made;
    }

    public static byte[] One(BntxTexture texture, ImageFileKind kind) => kind switch
    {
        ImageFileKind.Png => texture.ToPng(),
        ImageFileKind.PngStored => TexSharp.PngWriter.Encode(texture.ToRgba8(), texture.Width, texture.Height),
        _ => texture.ToDds().ToBytes(),
    };

    /// <summary>Writes the images into a folder as <c>Name.png</c> (or <c>.dds</c>), returning the paths. Characters a file name cannot hold become underscores.</summary>
    public static List<string> Write(byte[] bfres, IReadOnlySet<string>? names, ImageFileKind kind, string folder, List<string>? skipped = null)
    {
        Directory.CreateDirectory(folder);
        List<string> paths = [];
        char[] bad = Path.GetInvalidFileNameChars();
        foreach ((string name, byte[] bytes) in Make(bfres, names, kind, skipped))
        {
            string path = Path.Combine(folder, string.Concat(name.Select(c => bad.Contains(c) ? '_' : c)) + Extension(kind));
            File.WriteAllBytes(path, bytes);
            paths.Add(path);
        }

        return paths;
    }
}
