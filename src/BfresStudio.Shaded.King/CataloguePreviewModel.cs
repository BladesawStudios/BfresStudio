using BfresStudio.Import;

namespace BfresStudio.Shaded.King;

/// <summary>Makes the model a catalogue picture is drawn from.</summary>
/// <remarks>A material on show comes with the game's own file; one being tried on the open model is put into a copy of it.</remarks>
public static class CataloguePreviewModel
{
    // The game's file, or a copy of the open one with the material put in.
    public static (ModelDocument Document, int Model, string Material) Build(CataloguePreviewRequest request, IReadOnlyList<string> romfsPaths)
    {
        if (request.Target is not { } target || request.Placement is not { } placement)
        {
            ModelDocument source = BfresImporter.Load(request.ModelPath, romfsPaths);
            return (source, Holding(source, request.Material), request.Material);
        }

        byte[] bytes = target.Editor?.Write() ?? ModelFiles.ReadBytes(target.Path, romfsPaths);
        ModelDocument copy = BfresImporter.LoadBytes(bytes, target.Path, romfsPaths);
        IModelEditor editor = copy.Editor ?? throw new InvalidOperationException("The model cannot be edited.");
        return (editor.Apply(copy, placement), request.TargetModel, request.Material);
    }

    // Materials are copied from the first model that has them.
    internal static int Holding(ModelDocument document, string material)
    {
        for (int m = 0; m < document.Models.Count; m++)
            if (document.Models[m].Materials.Any(candidate => candidate.Name == material)) return m;
        return 0;
    }
}
