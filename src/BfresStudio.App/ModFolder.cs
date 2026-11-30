using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Asks for the mod folder that a file of a game dump is saved into, offering the one picked last.</summary>
/// <remarks>The dialog blocks until it closes.</remarks>
internal sealed class ModFolder(StudioState state)
{
    private string? _last;

    // Null when the user picks none, or one inside a game dump, which they are told is never written.
    public string? Pick(string romfs)
    {
        DialogResult folder = Dialog.FolderPicker(_last ?? Path.GetDirectoryName(romfs));
        if (!folder.IsOk) return null;
        if (GameFolders.IsVanilla(Path.Combine(folder.Path, "x")))
        {
            state.Message = "That folder is inside a game dump, which is never written. Pick or make a mod folder.";
            return null;
        }

        return _last = folder.Path;
    }
}
