using System.Numerics;

namespace BfresStudio;

/// <summary>The camera a material's preview is taken with: from the front, right and above, with the shapes using the material filling a square picture.</summary>
/// <remarks>Fitted to the vertices rather than to a ball around them, so a long or flat shape is not left small.</remarks>
public static class MaterialFraming
{
    private const float FovDegrees = 30f;
    private const int Centring = 4;

    // Null when no shape that draws uses the material.
    public static OrbitCamera? Of(ModelData model, int material)
    {
        List<Vector3> points = [.. model.Shapes.Where(s => s.MaterialIndex == material && s.Indices.Length > 0).SelectMany(Vertices)];
        if (points.Count == 0) return null;
        Vector3 min = points.Aggregate(Vector3.Min), max = points.Aggregate(Vector3.Max), center = (min + max) / 2f;
        float radius = MathF.Max(Vector3.Distance(min, max) / 2f, 1e-3f);
        OrbitCamera camera = new() { Target = center, FovDegrees = FovDegrees };
        // Perspective draws the near side larger, so the target moves until what is seen sits in the middle.
        for (int pass = 0; pass < Centring; pass++)
        {
            camera.Distance = camera.DistanceToFit(camera.Target, points, 1f);
            camera.Target += OffCentre(camera, points);
        }

        camera.Distance = camera.DistanceToFit(camera.Target, points, 1f);
        camera.NearPlane = MathF.Max(camera.Distance * 0.05f, 0.01f);
        camera.FarPlane = MathF.Max(camera.Distance + radius * 3f, 100f);
        return camera;
    }

    // From the target to the middle of what is seen, across the view.
    private static Vector3 OffCentre(OrbitCamera camera, List<Vector3> points)
    {
        Matrix4x4 seen = camera.View * camera.Projection(1f);
        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (Vector3 point in points)
        {
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), seen);
            Vector2 at = new Vector2(clip.X, clip.Y) / MathF.Max(clip.W, 1e-4f);
            (min, max) = (Vector2.Min(min, at), Vector2.Max(max, at));
        }

        Vector2 aside = (min + max) / 2f * camera.Distance * MathF.Tan(float.DegreesToRadians(FovDegrees) / 2f);
        return camera.Right * aside.X + camera.Up * aside.Y;
    }

    private static IEnumerable<Vector3> Vertices(ShapeData shape)
    {
        for (int v = 0; v < shape.VertexCount; v++)
            yield return new Vector3(shape.Positions[v * 3], shape.Positions[v * 3 + 1], shape.Positions[v * 3 + 2]);
    }
}
