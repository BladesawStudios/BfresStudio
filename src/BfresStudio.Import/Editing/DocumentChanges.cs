namespace BfresStudio.Import;

/// <summary>Makes a copy of a document with one model, object, material or bone changed.</summary>
/// <remarks>Documents are never changed in place, so the one before an edit stays as it was for undo.</remarks>
internal static class DocumentChanges
{
    public static ModelDocument ReplaceShape(ModelDocument doc, int model, int index, string name) =>
        With(doc, model, m => m with { Shapes = [.. m.Shapes.Select((s, i) => i == index ? s with { Name = name } : s)] });

    public static ModelDocument ReplaceMaterial(ModelDocument doc, int model, int index, Func<MaterialData, MaterialData> change) =>
        With(doc, model, m => m with { Materials = [.. m.Materials.Select((x, i) => i == index ? change(x) : x)] });

    public static ModelDocument ReplaceBone(ModelDocument doc, int model, int index, Func<BoneData, BoneData> change) =>
        With(doc, model, m => m with { Bones = [.. m.Skeleton.Select((x, i) => i == index ? change(x) : x)] });

    public static ModelDocument With(ModelDocument doc, int model, Func<ModelData, ModelData> change) =>
        doc with { Models = [.. doc.Models.Select((m, i) => i == model ? change(m) : m)] };
}
