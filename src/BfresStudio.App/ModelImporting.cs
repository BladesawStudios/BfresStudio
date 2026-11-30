using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Takes a glTF model file the user picks or drops and hands it to the import window.</summary>
/// <remarks>The window reads it with the options the user sets and adds what they pick. Only a model of a file that can be edited takes an import.</remarks>
internal sealed class ModelImporting(StudioState state)
{
    // path is the file to import, or null to ask which.
    public void Open(string? path)
    {
        if (state.Document is not { Editor: not null, Models.Count: > 0 } document)
        {
            state.Message = "Open the model to import into first.";
            return;
        }

        if (path is null)
        {
            DialogResult result = Dialog.FileOpen("glb,gltf", GameFolders.IsVanilla(document.Path) ? null : Path.GetDirectoryName(document.Path));
            if (!result.IsOk) return;
            path = result.Path;
        }

        try { state.ModelExchange.Pending = ModelSources.Open(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { state.Message = e.Message; }
    }
}
