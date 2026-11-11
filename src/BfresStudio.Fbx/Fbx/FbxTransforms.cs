using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>Works out where each model node of an FBX file stands: its transform under its parent, and in the world.</summary>
/// <remarks>
/// <para>
/// A node's transform is not just translation, rotation and scale: the format also has pre- and post-rotations, pivots and offsets, and a rotation order. They are put together as the
/// format defines them (translation, rotation offset, rotation pivot, pre-rotation, rotation, inverse post-rotation, inverse pivot, scaling offset and pivot, scale), so a file from any tool stands as it did there.
/// A world matrix is the node's own times its parent's. Matrices are row-vector, so what is applied first is on the left.
/// </para>
/// <para>
/// The geometric transform is the one a node applies to its own mesh and not to its children, and is kept apart.
/// </para>
/// </remarks>
internal sealed class FbxTransforms(FbxScene scene)
{
    private readonly Dictionary<long, Matrix4x4> _world = [];

    public Matrix4x4 Local(FbxObject model)
    {
        FbxProperties p = model.Properties;
        Vector3 t = p.Vector("Lcl Translation", Vector3.Zero), r = p.Vector("Lcl Rotation", Vector3.Zero), s = p.Vector("Lcl Scaling", Vector3.One);
        Vector3 pre = p.Vector("PreRotation", Vector3.Zero), post = p.Vector("PostRotation", Vector3.Zero);
        Vector3 rOffset = p.Vector("RotationOffset", Vector3.Zero), rPivot = p.Vector("RotationPivot", Vector3.Zero);
        Vector3 sOffset = p.Vector("ScalingOffset", Vector3.Zero), sPivot = p.Vector("ScalingPivot", Vector3.Zero);
        int order = p.Int("RotationOrder", 0);

        Matrix4x4 rotation = Euler(r, order), preRotation = Euler(pre, 0), postRotation = Euler(post, 0);
        Matrix4x4.Invert(postRotation, out Matrix4x4 postInverse);

        return Matrix4x4.CreateTranslation(-sPivot) * Matrix4x4.CreateScale(s) * Matrix4x4.CreateTranslation(sPivot) * Matrix4x4.CreateTranslation(sOffset)
            * Matrix4x4.CreateTranslation(-rPivot) * postInverse * rotation * preRotation * Matrix4x4.CreateTranslation(rPivot) * Matrix4x4.CreateTranslation(rOffset)
            * Matrix4x4.CreateTranslation(t);
    }

    // The transform a node applies to its own geometry only.
    public Matrix4x4 Geometric(FbxObject model)
    {
        FbxProperties p = model.Properties;
        return Matrix4x4.CreateScale(p.Vector("GeometricScaling", Vector3.One)) * Euler(p.Vector("GeometricRotation", Vector3.Zero), 0) * Matrix4x4.CreateTranslation(p.Vector("GeometricTranslation", Vector3.Zero));
    }

    public Matrix4x4 World(FbxObject model)
    {
        if (_world.TryGetValue(model.Id, out Matrix4x4 known)) return known;

        _world[model.Id] = Matrix4x4.Identity;
        Matrix4x4 local = Local(model);
        FbxObject? parent = scene.ParentModel(model);
        return _world[model.Id] = parent is null ? local : local * World(parent);
    }

    // Euler angles in degrees as a rotation, for the order the file names: 0 XYZ, 1 XZY, 2 YZX, 3 YXZ, 4 ZXY, 5 ZYX. The first letter is turned about first.
    private static Matrix4x4 Euler(Vector3 degrees, int order)
    {
        Matrix4x4 x = Matrix4x4.CreateRotationX(float.DegreesToRadians(degrees.X)), y = Matrix4x4.CreateRotationY(float.DegreesToRadians(degrees.Y)), z = Matrix4x4.CreateRotationZ(float.DegreesToRadians(degrees.Z));
        return order switch
        {
            1 => x * z * y,
            2 => y * z * x,
            3 => y * x * z,
            4 => z * x * y,
            5 => z * y * x,
            _ => x * y * z,
        };
    }
}
