using BfresStudio.Import;

namespace BfresStudio.Shaded.King;

/// <summary>Makes the model a catalogue picture is drawn from.</summary>
public static class CataloguePreviewModel
{
    /// <summary>The name the copied material has in a model made for a picture.</summary>
    public const string PreviewName = "__preview";

    /// <summary>The model to draw and the name of the material in it that is the one to see: the game's model as it is, or a copy of the open model, as it would be written, with the material added and given to the object.</summary>
    public static (ModelDocument Document, string Material) Build(CataloguePreviewRequest request, IReadOnlyList<string> romfsPaths)
    {
        if (request.Target is not { } target || request.Add is not { } add) return (BfresImporter.Load(request.ModelPath, romfsPaths), request.Material);
        byte[] bytes = target.Editor?.Write() ?? ModelFiles.ReadBytes(target.Path, romfsPaths);
        ModelDocument copy = BfresImporter.LoadBytes(bytes, target.Path, romfsPaths);
        IModelEditor editor = copy.Editor ?? throw new InvalidOperationException("The model cannot be edited.");
        int index = copy.Models[0].Materials.Count;
        ModelDocument edited = editor.Apply(copy, new Batch("Preview", [add with { Name = PreviewName }, new SetShapeMaterial(0, request.TargetShape, index, request.SkinCount, request.Attributes)]));
        return (edited, PreviewName);
    }
}
