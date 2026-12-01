using BfresStudio.Import;
using NativeFileDialogSharp;

namespace BfresStudio;

/// <summary>Takes a glTF model file the user picks or drops and hands it to the import window.</summary>
/// <remarks>The window reads it with the options the user sets and adds what they pick. Only a model of a file that can be edited takes an import.</remarks>
internal sealed class ModelImporting(StudioState state)
{
    // A null path asks which file.
    public void Open(string? path)
    {
        if (state.Document is not { Editor: not null, Models.Count: > 0 } document)
        {
            state.Message = "Open the model to import into first.";
            return;
        }

        path ??= PickGltf(document);
        if (path is null) return;
        try { state.ModelExchange.Pending = ModelSources.Open(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { state.Message = e.Message; }
    }

    // Starts beside the open model, unless that is in a game dump. Null when cancelled.
    public static string? PickGltf(ModelDocument beside)
    {
        DialogResult result = Dialog.FileOpen("glb,gltf", GameFolders.IsVanilla(beside.Path) ? null : Path.GetDirectoryName(beside.Path));
        return result.IsOk ? result.Path : null;
    }
}
