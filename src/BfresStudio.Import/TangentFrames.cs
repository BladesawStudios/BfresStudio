using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Makes the tangents and bitangents the games' shaders read for normal maps, four floats a vertex.</summary>
internal static class TangentFrames
{
    // One tangent (xyz, handedness in w) per vertex: the direction U grows along the surface, made square to the normal.
    public static float[] Tangents(float[] positions, float[] normals, float[] uvs, uint[] indices)
    {
        int count = positions.Length / 3;
        Vector3[] sum = new Vector3[count];
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = (int)indices[t], b = (int)indices[t + 1], c = (int)indices[t + 2];
            Vector3 p0 = new(positions[a * 3], positions[a * 3 + 1], positions[a * 3 + 2]);
            Vector3 e1 = new Vector3(positions[b * 3], positions[b * 3 + 1], positions[b * 3 + 2]) - p0, e2 = new Vector3(positions[c * 3], positions[c * 3 + 1], positions[c * 3 + 2]) - p0;
            float du1 = uvs[b * 2] - uvs[a * 2], dv1 = uvs[b * 2 + 1] - uvs[a * 2 + 1], du2 = uvs[c * 2] - uvs[a * 2], dv2 = uvs[c * 2 + 1] - uvs[a * 2 + 1];
            float det = du1 * dv2 - du2 * dv1;
            if (MathF.Abs(det) < 1e-12f) continue;
            Vector3 tangent = (e1 * dv2 - e2 * dv1) / det;
            sum[a] += tangent;
            sum[b] += tangent;
            sum[c] += tangent;
        }

        float[] result = new float[count * 4];
        for (int v = 0; v < count; v++)
        {
            Vector3 n = new(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), t = sum[v] - n * Vector3.Dot(n, sum[v]);
            if (t.LengthSquared() < 1e-12f) t = MathF.Abs(n.X) < 0.9f ? Vector3.Cross(n, Vector3.UnitX) : Vector3.Cross(n, Vector3.UnitY);
            t = t.LengthSquared() < 1e-12f ? Vector3.UnitX : Vector3.Normalize(t);
            (result[v * 4], result[v * 4 + 1], result[v * 4 + 2], result[v * 4 + 3]) = (t.X, t.Y, t.Z, 1f);
        }

        return result;
    }

    // The bitangent is the normal crossed with the tangent, turned by the handedness in the tangent's w.
    public static float[] Bitangents(float[] normals, float[] tangents)
    {
        int count = normals.Length / 3;
        float[] bitangents = new float[count * 4];
        for (int v = 0; v < count; v++)
        {
            Vector3 b = Vector3.Cross(new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), new Vector3(tangents[v * 4], tangents[v * 4 + 1], tangents[v * 4 + 2])) * tangents[v * 4 + 3];
            (bitangents[v * 4], bitangents[v * 4 + 1], bitangents[v * 4 + 2], bitangents[v * 4 + 3]) = (b.X, b.Y, b.Z, 1f);
        }

        return bitangents;
    }
}
