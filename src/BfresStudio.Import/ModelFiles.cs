using Yaz0Sharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Reads a model file's bytes, undoing the game's compression when the file has it: zstd, the mesh codec, or Yaz0.</summary>
/// <remarks>
/// <c>.zs</c> files need the dictionaries in a game's <c>Pack/ZsDic.pack.zs</c>, tried from the folder above the file first, then each source folder. Games share dictionary IDs, so the wrong one can
/// decompress to garbage without an error: BFRES and BNTX results must start as one. Yaz0 (<c>.sbfres</c>) needs no dictionary.
/// </remarks>
public static class ModelFiles
{
    public static byte[] ReadBytes(string path, IEnumerable<string> sources)
    {
        byte[] data = File.ReadAllBytes(path);
        if (IsMeshCodec(path)) return MeshCodecProcess.Unpack(data, path);
        if (Yaz0.IsCompressed(data)) return UnpackYaz0(data, path);
        if (!ZsDic.IsCompressed(data)) return data;
        HashSet<string> tried = new(StringComparer.OrdinalIgnoreCase);
        bool broke = false, misread = false;
        foreach (string source in (FindRomfs(path) is { } own ? new[] { own } : []).Concat(sources))
        {
            if (!tried.Add(Path.TrimEndingDirectorySeparator(source))) continue;
            if (TryDecompress(data, path, source, ref broke) is not { } result) continue;
            if (StartsAsNamed(result, path)) return result;
            misread = true;
        }

        // Wrong dictionaries mostly give wrong bytes, so a failure with none of that points at the file.
        if (broke && !misread) throw new DamagedFileException(path, advice: "If it is from a game whose romfs you have not added, add that under Preferences > Game.");
        throw new InvalidDataException($"{Path.GetFileName(path)} is compressed and none of your romfs paths can open it. Add the game's romfs folder in Preferences > Game.");
    }

    // Mesh codec models need no dictionary.
    public static bool IsMeshCodec(string path) => path.EndsWith(".mc", StringComparison.OrdinalIgnoreCase);

    // In this process, for files the studio trusts; MeshCodecProcess reads the ones a user picks.
    public static byte[] UnpackMc(byte[] data, string path)
    {
        byte[]? model;
        McSharp.McStatus status;
        try { model = McSharp.MeshCodec.DecompressMc(data, out status); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new DamagedFileException(path, e); }
        // The Switch 2 game's romfs holds a few files of a newer version, beside the .zs files it uses.
        if (status == McSharp.McStatus.UnsupportedVersion) throw UnknownCodec(path);
        return model ?? throw new DamagedFileException(path);
    }

    internal static InvalidDataException UnknownCodec(string path) => new($"{Path.GetFileName(path)} is packed with a version of the mesh codec that cannot be read.");

    // Unpacks mesh codec and zstd to plain BFRES.
    public static byte[] ReadModel(string romfs, string relative, ZsDic? dictionaries)
    {
        string path = Path.Combine(romfs, relative);
        byte[] data = File.ReadAllBytes(path);
        if (IsMeshCodec(path)) return UnpackMc(data, path);
        if (Yaz0.IsCompressed(data)) return UnpackYaz0(data, path);
        return ZsDic.IsCompressed(data) ? (dictionaries ?? throw new InvalidDataException("Decompressing needs the game's dictionaries.")).Decompress(data, path) : data;
    }

    private static byte[] UnpackYaz0(byte[] data, string path)
    {
        try { return Yaz0.Decompress(data); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new DamagedFileException(path, e); }
    }

    // Null when no folder above has ZsDic.pack.zs.
    public static string? FindRomfs(string path) => Folders.Above(path).Select(dir => dir.FullName).FirstOrDefault(HasDictionaries);

    public static bool HasDictionaries(string folder) => File.Exists(Path.Combine(folder, "Pack", "ZsDic.pack.zs"));

    // False only for BFRES or BNTX names with the wrong magic.
    private static bool StartsAsNamed(ReadOnlySpan<byte> data, string path)
    {
        if (path.EndsWith(".bfres.zs", StringComparison.OrdinalIgnoreCase)) return data.StartsWith("FRES"u8);
        return !path.EndsWith(".bntx.zs", StringComparison.OrdinalIgnoreCase) || data.StartsWith("BNTX"u8);
    }

    // Null when it can't; broke is set where the decompressor itself refuses the file, not where a dictionary is missing.
    private static byte[]? TryDecompress(byte[] data, string path, string folder, ref bool broke)
    {
        if (!HasDictionaries(folder)) return null;
        ZsDic dictionaries;
        try { dictionaries = ZsDic.FromRomfs(folder); }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
        using (dictionaries)
        {
            try { return dictionaries.Decompress(data, path); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                broke |= e is ZstdSharp.ZstdException;
                return null;
            }
        }
    }
}
