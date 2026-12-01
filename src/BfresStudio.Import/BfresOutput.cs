using BfresSharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Puts a written file on disk, a BFRES compressed again when its path asks for it.</summary>
/// <remarks>
/// Game dumps are never written. Bytes are read back before writing, so a bad write never replaces a file. <c>.zs</c> paths need the game's <c>Pack/ZsDic.pack.zs</c>. The first overwrite keeps a
/// <c>.bak</c>, and writes go through a temporary file.
/// </remarks>
internal static class BfresOutput
{
    // document supplies the game whose dictionaries compress the file.
    public static byte[] Write(Func<byte[]> contents, string path, ModelDocument document, IEnumerable<string> romfsPaths)
    {
        byte[] bytes = Packed(contents, path, document, romfsPaths);
        Replace(path, bytes);
        return bytes;
    }

    // Verified by reading back, then compressed as the path's extension asks.
    public static byte[] Packed(Func<byte[]> contents, string path, ModelDocument document, IEnumerable<string> romfsPaths)
    {
        byte[] bytes = contents();
        try { BfresFile.Read(bytes); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"The edited file could not be read back, so nothing was written: {e.Message}", e); }
        if (path.EndsWith(".zs", StringComparison.OrdinalIgnoreCase)) bytes = Compress(bytes, path, GameFolders.DictionariesFor(GameProfiles.Detect(document), document.Path, romfsPaths));
        else if (ModelFiles.IsMeshCodec(path)) bytes = PackMc(bytes);
        else if (path.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase)) bytes = Yaz0Sharp.Yaz0.Compress(bytes);
        return bytes;
    }

    public static void Replace(string path, byte[] bytes)
    {
        if (GameFolders.IsVanilla(path)) throw new InvalidOperationException("That path is inside a game dump, which is never written. Save into a mod folder instead.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string backup = path + ".bak", temp = path + ".tmp";
        if (File.Exists(path) && !File.Exists(backup)) File.Copy(path, backup);
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

    // The writer inlines buffers, so the header bit promising a separate mesh section is cleared.
    private static byte[] PackMc(byte[] bytes)
    {
        if (McSharp.McEncoder.DeclaresMeshSection(bytes))
        {
            bytes = (byte[])bytes.Clone();
            bytes[0xee] &= 0xf7;
        }

        return McSharp.McEncoder.CompressMc(bytes);
    }

    private static byte[] Compress(byte[] bytes, string path, string? romfs)
    {
        if (romfs is null) throw new InvalidDataException("Saving a .zs file needs this game's romfs folder for its dictionaries. Add it in Preferences > Game, or save as a plain .bfres.");
        using ZsDic dictionaries = ZsDic.FromRomfs(romfs);
        return dictionaries.Compress(bytes, path);
    }
}
