using BfresSharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Puts a written file on disk, a BFRES compressed again when its path asks for it.</summary>
/// <remarks>
/// A path inside a game dump is refused. The bytes are read back as a BFRES before anything is written, so a file the writer got wrong never replaces the one on disk. A path ending in <c>.zs</c> is
/// compressed with the dictionary the game uses for that kind of file, which needs that game's <c>Pack/ZsDic.pack.zs</c> (the romfs above the owning document's file, else a configured path of its game).
/// Overwriting a file keeps its first version beside it as <c>.bak</c>, once, so the original is never lost to a bad edit. The write goes to a temporary file and replaces the target in one step.
/// </remarks>
internal static class BfresOutput
{
    // document is the opened one, whose game the dictionaries are taken from.
    public static void Write(Func<byte[]> contents, string path, ModelDocument document, IEnumerable<string> romfsPaths) => Replace(path, Packed(contents, path, document, romfsPaths));

    // The bytes of a file as the path stores them: read back first, then compressed as its name asks.
    public static byte[] Packed(Func<byte[]> contents, string path, ModelDocument document, IEnumerable<string> romfsPaths)
    {
        byte[] bytes = contents();
        try { BfresFile.Read(bytes); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"The edited file could not be read back, so nothing was written: {e.Message}", e); }
        if (path.EndsWith(".zs", StringComparison.OrdinalIgnoreCase)) bytes = Compress(bytes, path, GameFolders.DictionariesFor(GameProfiles.Detect(document), document.Path, romfsPaths));
        else if (ModelFiles.IsMeshCodec(path)) bytes = PackMc(bytes, path);
        else if (path.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase)) bytes = Yaz0Sharp.Yaz0.Compress(bytes);
        return bytes;
    }

    public static void Replace(string path, byte[] bytes)
    {
        if (GameFolders.IsVanilla(path)) throw new InvalidOperationException("That path is inside a game dump, which is never written. Save into a mod folder instead.");
        string backup = path + ".bak", temp = path + ".tmp";
        if (File.Exists(path) && !File.Exists(backup)) File.Copy(path, backup);
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

    // The writer lays a file out whole, buffers inside it, so it is packed as a plain mesh codec package: the header bit that says the buffers wait in a separate mesh section is cleared, as it no longer holds.
    private static byte[] PackMc(byte[] bytes, string path)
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
