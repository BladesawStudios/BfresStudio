using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Writes a model of the open file, and the clips chosen to go with it, as a GLB where the user says.</summary>
/// <remarks>The file is written, and its clips read, as a <see cref="BackgroundJob"/>. A path inside a romfs is refused.</remarks>
internal sealed class ModelExporting(StudioState state, BackgroundJob job)
{
    public void Export(ModelExportRequest request)
    {
        if (state.Document is not { } document || (uint)request.Model >= (uint)document.Models.Count || Destination(document) is not { } path) return;
        string[] romfs = [.. state.Settings.RomfsPaths];
        job.Start($"Writing {Path.GetFileName(path)}...", () =>
        {
            GltfExport export = GltfExporter.Write(document, request.Model, Read(document, request.Clips, romfs), request.Textures, state.Game);
            File.WriteAllBytes(path, export.Bytes);
            string with = export.Animations == 0 ? "" : $" with {export.Animations} animation{(export.Animations == 1 ? "" : "s")}";
            return () => state.Message = string.Join(' ', export.Notes.Prepend($"Wrote {Path.GetFileName(path)}{with}."));
        });
    }

    private string? Destination(ModelDocument document)
    {
        DialogResult result = Dialog.FileSave("glb", GameFolders.Protecting(document.Path, state.Settings.RomfsPaths) is null ? Path.GetDirectoryName(document.Path) : null);
        if (!result.IsOk) return null;
        string path = Path.ChangeExtension(result.Path, ".glb");
        if (GameFolders.Protecting(path, state.Settings.RomfsPaths) is null) return path;
        state.Message = "That folder is inside a romfs, which is never written. Pick another.";
        return null;
    }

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
