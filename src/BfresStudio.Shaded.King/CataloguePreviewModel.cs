using BfresStudio.Import;

namespace BfresStudio.Shaded.King;

/// <summary>Makes the model a catalogue picture is drawn from.</summary>
public static class CataloguePreviewModel
{
    /// <summary>The file to draw, which of its models, and the name of the material in it that is the one to see: the game's file as it is, or a copy of the open one, as it would be written, with the material put in it.</summary>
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

    // The first model with a material of that name, as a material is copied from the first that has it.
    internal static int Holding(ModelDocument document, string material)
    {
        for (int m = 0; m < document.Models.Count; m++)
            if (document.Models[m].Materials.Any(candidate => candidate.Name == material)) return m;
        return 0;
    }
}
