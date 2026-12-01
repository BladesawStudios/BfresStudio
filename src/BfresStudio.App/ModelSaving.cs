using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Writes the open file back to where it came from, or to a path the user picks, with the game texture files that go with it.</summary>
/// <remarks>
/// A file of a game's romfs is read-only: it is saved into a mod folder the user picks, in the same place relative to it, so the folder can be dropped over the game's romfs as it is. Whether the file was
/// written is reported to <see cref="UnsavedQuestion"/>, and the user is told what was written or why nothing was.
/// </remarks>
internal sealed class ModelSaving(StudioState state, ModFolder mods)
{
    public void Save() => Write(null);

    public void SaveAs()
    {
        if (state.Document is not { Editor: not null } document) return;
        if (mods.Romfs(document.Path) is { } romfs) { SaveToMod(document, romfs); return; }
        string name = Path.GetFileName(document.Path), suffix = name.Contains('.') ? name[name.IndexOf('.')..] : "";
        DialogResult result = Dialog.FileSave(suffix.TrimStart('.'), Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        string path = result.Path;
        if (Path.GetExtension(path).Length == 0) path += suffix;
        Write(path);
    }

    // Saves the model at its romfs path inside the mod folder, and its textures with it.
    private void SaveToMod(ModelDocument document, string romfs)
    {
        if (mods.Pick(romfs) is not { } folder)
        {
            state.Unsaved.Saved(false);
            return;
        }

        Write(Path.Combine(folder, Path.GetRelativePath(romfs, document.Path)), folder);
    }

    private void Write(string? target, string? modRoot = null)
    {
        if (state.Document is not { Editor: not null } document) return;
        if (target is null && mods.Romfs(document.Path) is { } romfs) { SaveToMod(document, romfs); return; }
        string path = target ?? document.Path;
        if (mods.Romfs(path) is not null)
        {
            state.Unsaved.Saved(false);
            state.Message = "That path is inside a romfs, which is never written. Save into a mod folder instead.";
            return;
        }

        try
        {
            PackedSave? pack = ModelSaver.Save(document, path, [.. state.Settings.RomfsPaths, .. (GameFolders.Find(document.Path) is { } own ? new[] { own } : [])], modRoot);
            (int files, string? folder) = GameTextureFiles.Write(document, state.Game, path, modRoot, state.Settings.RomfsPaths);
            if (target is not null) state.SetPath(path);
            state.Unsaved.Saved(true);
            state.Message = $"Saved {Path.GetFileName(path)}" + (files == 0 ? "." : $" and {files} texture file{(files == 1 ? "" : "s")} in {folder}.") + SaveNotes.Of(pack);
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Unsaved.Saved(false);
            state.Message = e.Message;
        }
    }
}
