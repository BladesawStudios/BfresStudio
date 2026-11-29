using System.Numerics;

namespace BfresStudio;

/// <summary>A document as it stands in a pose, for the code that works on the geometry and bones themselves: drawing the skeleton and finding what was clicked.</summary>
/// <remarks>The views draw the model's surface from the file's geometry and the pose, so only these two make a posed copy.</remarks>
public static class PosedDocument
{
    // The document with every posed bone's joint where the pose puts it.
    public static ModelDocument Bones(ModelDocument document, PosedFrame frame) =>
        document with { Models = [.. document.Models.Select((m, i) => frame.Models[i] is { } pose ? MoveBones(m, pose) : m)] };

    // The same with the vertices moved too.
    public static ModelDocument Whole(ModelDocument document, PosedFrame frame) => document with
    {
        Models = [.. document.Models.Select((m, i) => frame.Models[i] is { } pose ? MoveBones(m, pose) with { Shapes = [.. m.Shapes.Select(s => Move(s, pose.Skin))] } : m)],
    };

    private static ModelData MoveBones(ModelData model, PosedModel pose) =>
        model with { Bones = [.. model.Skeleton.Select((b, i) => b with { Head = pose.Bones[i].Translation })] };

    private static ShapeData Move(ShapeData shape, Matrix4x4[] skin)
    {
        if (shape.Skin is not { } weights) return shape;
        float[] positions = new float[shape.Positions.Length];
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        for (int v = 0; v < shape.VertexCount; v++)
        {
            Vector3 at = new(shape.Positions[v * 3], shape.Positions[v * 3 + 1], shape.Positions[v * 3 + 2]), moved = Vector3.Zero;
            float total = 0f;
            for (int k = v * weights.Influences; k < (v + 1) * weights.Influences; k++)
            {
                float weight = weights.Weights[k];
                if (weight <= 0f || (uint)weights.Bones[k] >= (uint)skin.Length) continue;
                moved += Vector3.Transform(at, skin[weights.Bones[k]]) * weight;
                total += weight;
            }

            moved = total > 0f ? moved / total : at;
            (positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]) = (moved.X, moved.Y, moved.Z);
            min = Vector3.Min(min, moved);
            max = Vector3.Max(max, moved);
        }

        return shape with { Positions = positions, Min = shape.VertexCount > 0 ? min : shape.Min, Max = shape.VertexCount > 0 ? max : shape.Max };
    }
}
