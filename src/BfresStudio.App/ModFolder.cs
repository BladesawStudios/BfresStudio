using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for the mod folder that a game's file is saved into, offering the one picked last.</summary>
/// <remarks>The dialog blocks until it closes.</remarks>
internal sealed class ModFolder(StudioState state)
{
    private string? _last;

    // The romfs a path is in, which is never written; null elsewhere.
    public string? Romfs(string path) => GameFolders.Protecting(path, state.Settings.RomfsPaths);

    // Null when none is picked, or when the pick is inside a romfs.
    public string? Pick(string romfs)
    {
        DialogResult folder = Dialog.FolderPicker(_last ?? Path.GetDirectoryName(romfs));
        if (!folder.IsOk) return null;
        if (Romfs(Path.Combine(folder.Path, "x")) is not null)
        {
            state.Message = "That folder is inside a romfs, which is never written. Pick or make a mod folder.";
            return null;
        }

        return _last = folder.Path;
    }
}
