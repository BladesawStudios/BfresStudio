using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Writes the open model and chosen clips as a GLB where the user says.</summary>
/// <remarks>The clips are read and the file is written as a <see cref="BackgroundJob"/>. A path inside a game dump is refused.</remarks>
internal sealed class AnimationExporting(StudioState state, BackgroundJob job)
{
    public void Export(IReadOnlyList<ClipReference> clips, bool textures)
    {
        if (state.Document is not { Models.Count: > 0 } document) return;
        string? beside = GameFolders.IsVanilla(document.Path) ? null : Path.GetDirectoryName(document.Path);
        DialogResult result = Dialog.FileSave("glb", beside);
        if (!result.IsOk) return;
        string path = Path.ChangeExtension(result.Path, ".glb");
        if (GameFolders.IsVanilla(path))
        {
            state.Message = "That folder is inside a game dump, which is never written. Pick another.";
            return;
        }

        string[] romfs = [.. state.Settings.RomfsPaths];
        job.Start($"Writing {Path.GetFileName(path)}...", () =>
        {
            GltfExport export = GltfExporter.Write(document, 0, Read(document, clips, romfs), textures);
            File.WriteAllBytes(path, export.Bytes);
            string said = $"Wrote {Path.GetFileName(path)} with {export.Animations} animation{(export.Animations == 1 ? "" : "s")}.";
            return () => state.Message = string.Join(' ', export.Notes.Prepend(said));
        });
    }

    // Each file is read once, and the open one is read already.
    private static List<AnimationClip> Read(ModelDocument document, IReadOnlyList<ClipReference> wanted, string[] romfs)
    {
        List<AnimationClip> clips = [];
        foreach (IGrouping<string, ClipReference> file in wanted.GroupBy(c => c.File, StringComparer.OrdinalIgnoreCase))
        {
            IReadOnlyList<AnimationClip> held = file.Key.Equals(document.Path, StringComparison.OrdinalIgnoreCase) && document.Animations is { } own
                ? own : AnimationReader.Read(file.Key, romfs, document).Clips;
            clips.AddRange(file.Select(c => held.FirstOrDefault(c.Names) ?? throw new InvalidDataException($"{Path.GetFileName(file.Key)} no longer holds {c.Clip}.")));
        }

        return clips;
    }
}
