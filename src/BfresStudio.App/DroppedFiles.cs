using BfresStudio.Import;

namespace BfresStudio;

/// <summary>Takes a file dropped on the window to whatever reads it.</summary>
/// <remarks>
/// A glTF file with animations brings them to the open model, and one without is a model to import into it. Anything else is a file to open.
/// </remarks>
internal sealed class DroppedFiles(StudioState state, ModelOpener opener)
{
    public void Take(string path)
    {
        if (!ModelSources.IsGltf(path)) opener.Start(path);
        else
        {
            try
            {
                if (GltfImporter.HasAnimations(File.ReadAllBytes(path))) state.Animations.Exchange.RequestImport(path);
                else state.ModelExchange.RequestImport(path: path);
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException) { state.Message = e.Message; }
        }
    }
}
