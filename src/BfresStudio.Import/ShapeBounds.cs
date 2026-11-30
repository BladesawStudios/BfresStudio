using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

/// <summary>The boxes and spheres a file states around an object, which the game culls it and picks its level of detail by.</summary>
/// <remarks>
/// As in the games' own files, a smoothly skinned object is measured in the spaces of the bones that move it, each vertex in that of every bone that pulls on it, and any other object where its
/// vertices are stored. Each level has a box for its one sub mesh and one for itself. From version 10 a sphere is stated for each bone the object follows, and before it a radius for each level.
/// </remarks>
internal sealed class ShapeBounds(ShapeSkin skin, Skeleton skeleton)
{
    public void Put(Shape shape, ShapeLevels levels, int version)
    {
        Bounding[] boxes = [.. Enumerable.Range(0, levels.Count).Select(level => Box(levels.Of(level).SelectMany(Places).Select(p => p.At)))];
        shape.SubMeshBoundings = [.. boxes.SelectMany(box => new[] { box, box })];
        if (version < 10)
        {
            shape.Radii = [.. boxes.Select(box => box.Extent.Length())];
            return;
        }

        ILookup<int, Vector3> byBone = levels.Vertices.SelectMany(Places).ToLookup(p => p.Bone, p => p.At);
        shape.BoundingRadii = skin.Followed.Count == 0
            ? [Sphere([.. byBone.SelectMany(g => g)])]
            : [.. skin.Followed.Select(bone => Sphere([.. byBone[bone]]))];
    }

    // Where a vertex of the object is for each bone that moves it, with the bone, or -1 where it names none.
    private IEnumerable<(int Bone, Vector3 At)> Places(int vertex)
    {
        Vector3 p = new(skin.Positions[vertex * 3], skin.Positions[vertex * 3 + 1], skin.Positions[vertex * 3 + 2]);
        if (skin.Matrices is not { } matrices)
        {
            yield return (skin.Followed.Count > 0 ? skin.Followed[0] : -1, p);
            yield break;
        }

        if (skin.Weights is not { } weights)
        {
            yield return (skeleton.MatrixToBoneList[matrices[vertex]], p);
            yield break;
        }

        for (int k = 0; k < 4; k++)
        {
            if (weights[vertex * 4 + k] == 0) continue;
            int matrix = matrices[vertex * 4 + k];
            Matrix3x4 m = skeleton.InverseModelMatrices[matrix];
            yield return (skeleton.MatrixToBoneList[matrix], new Vector3(m.M11 * p.X + m.M12 * p.Y + m.M13 * p.Z + m.M14,
                m.M21 * p.X + m.M22 * p.Y + m.M23 * p.Z + m.M24, m.M31 * p.X + m.M32 * p.Y + m.M33 * p.Z + m.M34));
        }
    }

    private static Bounding Box(IEnumerable<Vector3> points)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (Vector3 p in points)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return min.X > max.X ? new Bounding(Vector3.Zero, Vector3.Zero) : new Bounding((min + max) / 2f, (max - min) / 2f);
    }

    // Centred in the middle of the points' box, and reaching the furthest of them.
    private static Vector4 Sphere(Vector3[] points)
    {
        if (points.Length == 0) return Vector4.Zero;
        Vector3 center = Box(points).Center;
        return new Vector4(center, points.Max(p => Vector3.Distance(p, center)));
    }
}
