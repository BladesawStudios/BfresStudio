using BfresSharp;
using BfresSharp.Model;

namespace BfresStudio.Import;

/// <summary>Writes clips into an animation file other than the opened one.</summary>
/// <remarks>
/// Each clip takes the place of the file's animation of its name and family, or joins the others; everything else in the file is written back as it was. The file is written as <see cref="BfresOutput"/>
/// writes every BFRES: never into a game dump, and keeping the first version of a file it overwrites.
/// </remarks>
public static class AnimationSaver
{
    // source and target may be the same. The clips were made for that model of the document.
    public static PackedSave? Save(string source, string target, ModelDocument document, int modelIndex, IReadOnlyList<AnimationClip> clips, IEnumerable<string> romfsPaths)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        byte[] bytes = ModelFiles.ReadBytes(source, folders);
        ResFile file;
        try { file = BfresFile.Read(bytes); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"{Path.GetFileName(source)} could not be read: {e.Message}", e); }
        string? romfs = GameFolders.For(source, bytes, folders);
        using TextureSources? sources = romfs is null ? null : new TextureSources(document.Path, romfs, folders);
        foreach (AnimationClip clip in clips) AnimationWriter.Put(file, clip, document.Models[modelIndex].Scaling, sources?.Names);
        byte[] written = BfresOutput.Write(() => BfresFile.Write(file), target, document, folders);
        return BotwPacks.Follow(document, target, written, null, folders);
    }
}
