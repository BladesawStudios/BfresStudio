using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>What turns a file's own space into the game's: its axes and its units.</summary>
/// <remarks>
/// <para>
/// An FBX file says which of its axes is up, which is front and which is to the right (the coordinate axis), each with a sign, and how many centimetres one of its units is.
/// That is all an exporter's axis and scale settings change, so reading it back makes the settings of the exporter not matter. The game's own space is the one the export that works for it
/// declares: X right, Y up, front on +Z, in metres. A file's vectors are taken to that space by naming each as its parts along the file's right, up and front and rebuilding them from the game's.
/// </para>
/// <para>
/// A file whose three axes do not make a right-handed system is a mirror image of the game's; Mirrored says so, and what flips a triangle's winding follows from it.
/// </para>
/// </remarks>
internal sealed class FbxSpace
{
    // The game's right, up and front, as the export that works for it declares them: Blender with Y up and -Z forward writes front +Z, which is the format's own default.
    private static readonly Vector3 GameRight = new(1, 0, 0), GameUp = new(0, 1, 0), GameFront = new(0, 0, 1);

    public FbxSpace(FbxProperties settings, float rotateXDegrees, float scaleMultiplier)
    {
        Vector3 up = Axis(settings, "UpAxis", "UpAxisSign", 1, 1);
        Vector3 front = Axis(settings, "FrontAxis", "FrontAxisSign", 2, 1);
        Vector3 right = Axis(settings, "CoordAxis", "CoordAxisSign", 0, 1);

        // Row i is where the file's axis i goes.
        Vector3 Image(Vector3 axis) => Vector3.Dot(axis, right) * GameRight + Vector3.Dot(axis, up) * GameUp + Vector3.Dot(axis, front) * GameFront;
        Matrix4x4 axes = new(
            Image(Vector3.UnitX).X, Image(Vector3.UnitX).Y, Image(Vector3.UnitX).Z, 0,
            Image(Vector3.UnitY).X, Image(Vector3.UnitY).Y, Image(Vector3.UnitY).Z, 0,
            Image(Vector3.UnitZ).X, Image(Vector3.UnitZ).Y, Image(Vector3.UnitZ).Z, 0,
            0, 0, 0, 1);

        Mirrored = Vector3.Dot(Vector3.Cross(right, up), front) < 0;
        UnitsInCentimetres = (float)settings.Number("UnitScaleFactor", 1);
        Scale = UnitsInCentimetres / 100f * scaleMultiplier;
        Rotation = axes * Matrix4x4.CreateRotationX(float.DegreesToRadians(rotateXDegrees));
        Flips = Vector3.Dot(Vector3.Cross(new Vector3(Rotation.M11, Rotation.M12, Rotation.M13), new Vector3(Rotation.M21, Rotation.M22, Rotation.M23)), new Vector3(Rotation.M31, Rotation.M32, Rotation.M33)) < 0;
        IsGameSpace = axes == Matrix4x4.Identity;
    }

    // The matrix that turns a file's directions into the game's, with no scale.
    public Matrix4x4 Rotation { get; }

    // The factor from the file's units to metres, with the importer's own scale in it.
    public float Scale { get; }

    public float UnitsInCentimetres { get; }

    // Whether the file's axes declare a left-handed system.
    public bool Mirrored { get; }

    // Whether turning the file's space into the game's reverses the winding of a triangle.
    public bool Flips { get; }

    // Whether the file's axes are already the game's, so nothing is turned.
    public bool IsGameSpace { get; }

    // A world matrix of the file's space as it is in the game's: its directions turned, and its position turned and scaled.
    public Matrix4x4 ToGame(Matrix4x4 world)
    {
        Matrix4x4 m = world * Rotation;
        m.M41 *= Scale;
        m.M42 *= Scale;
        m.M43 *= Scale;
        return m;
    }

    public Vector3 PointToGame(Vector3 p) => Vector3.TransformNormal(p, Rotation) * Scale;

    public Vector3 DirectionToGame(Vector3 d) => Vector3.TransformNormal(d, Rotation);

    private static Vector3 Axis(FbxProperties settings, string axis, string sign, int fallbackAxis, int fallbackSign)
    {
        int index = Math.Clamp(settings.Int(axis, fallbackAxis), 0, 2);
        float s = settings.Int(sign, fallbackSign) < 0 ? -1 : 1;
        return index switch { 0 => new Vector3(s, 0, 0), 1 => new Vector3(0, s, 0), _ => new Vector3(0, 0, s) };
    }
}
