using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Writes the open file's textures as image files into a folder the user picks.</summary>
/// <remarks>The selected texture or all of them are written as they are now, edits included, saved or not. A folder inside a romfs is refused.</remarks>
internal sealed class ImageExporting(StudioState state, ModFolder mods)
{
    public void Export(bool all, ImageFileKind kind)
    {
        if (state.Document is not { Editor: { } editor } document) return;
        HashSet<string>? names = all ? null : state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count ? [document.Textures[state.SelectedTexture].Name] : null;
        if (!all && names is null) return;
        DialogResult folder = Dialog.FolderPicker(mods.Romfs(document.Path) is null ? Path.GetDirectoryName(document.Path) : null);
        if (!folder.IsOk) return;
        if (mods.Romfs(Path.Combine(folder.Path, "x")) is not null)
        {
            state.Message = "That folder is inside a romfs, which is never written. Pick another.";
            return;
        }

        try
        {
            List<string> skipped = [];
            List<string> written = TextureImages.Write(editor.Write(), names, kind, folder.Path, skipped, document.Textures);
            state.Message = $"Wrote {written.Count} image file{(written.Count == 1 ? "" : "s")} to {folder.Path}." + (skipped.Count == 0 ? "" : $" Skipped {skipped.Count}: {skipped[0]}");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }
}
