using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Writes the open file's own textures as image files into a folder the user picks.</summary>
/// <remarks>The selected texture or all of them are written as they are now, edits included, saved or not.</remarks>
internal sealed class ImageExporting(StudioState state)
{
    public void Export(bool all, ImageFileKind kind)
    {
        if (state.Document is not { Editor: { } editor } document) return;
        HashSet<string>? names = all ? null : state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count ? [document.Textures[state.SelectedTexture].Name] : null;
        if (!all && names is null) return;
        DialogResult folder = Dialog.FolderPicker(Path.GetDirectoryName(document.Path));
        if (!folder.IsOk) return;
        try
        {
            List<string> skipped = [];
            List<string> written = TextureImages.Write(editor.Write(), names, kind, folder.Path, skipped);
            state.Message = $"Wrote {written.Count} image file{(written.Count == 1 ? "" : "s")} to {folder.Path}." + (skipped.Count == 0 ? "" : $" Skipped {skipped.Count}: {skipped[0]}");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            state.Message = e.Message;
        }
    }
}
