using System.Numerics;

namespace BfresStudio;

/// <summary>A camera that orbits a target point at a distance, with a perspective or an orthographic lens.</summary>
/// <remarks>
/// Yaw turns around the Y axis and pitch tilts above or below the target; at yaw and pitch 0 the camera sits on +Z looking at the target. The camera's own axes are built from
/// yaw and pitch, never from a world up vector, so the top and bottom views do not degenerate. Matrices follow OpenGL's clip space (depth from -1 to 1) and are meant to be
/// uploaded as they are. The orthographic lens shows the same height at the target as the perspective one, so switching keeps the framing.
/// </remarks>
public sealed class OrbitCamera
{
    public const float MaxPitch = MathF.PI / 2f;
    public const float MinDistance = 0.01f;
    // How many times as far to the sides a fitted picture reaches as what it holds, so nothing touches its edge.
    public const float FitRoom = 1.08f;

    public Vector3 Target { get; set; }

    public float Distance { get; set; } = 6f;

    public float Yaw { get; set; } = 0.55f;

    public float Pitch { get; set; } = 0.38f;

    public float FovDegrees { get; set; } = 40f;

    public float NearPlane { get; set; } = 0.05f;

    public float FarPlane { get; set; } = 4000f;

    public bool Orthographic { get; set; }

    public Vector3 Backward => new(MathF.Cos(Pitch) * MathF.Sin(Yaw), MathF.Sin(Pitch), MathF.Cos(Pitch) * MathF.Cos(Yaw));

    public Vector3 Right => new(MathF.Cos(Yaw), 0f, -MathF.Sin(Yaw));

    public Vector3 Up => Vector3.Cross(Backward, Right);

    public Vector3 Eye => Target + Backward * Distance;

    public Matrix4x4 View => Matrix4x4.CreateLookAt(Eye, Target, Up);

    // The view as it is now through a perspective lens, as a camera of its own that later moves leave alone: what a game renderer draws from.
    public OrbitCamera PerspectiveCopy() => new() { Target = Target, Distance = Distance, Yaw = Yaw, Pitch = Pitch, FovDegrees = FovDegrees, NearPlane = NearPlane, FarPlane = FarPlane };

    public Matrix4x4 Projection(float aspect)
    {
        float fov = FovDegrees * MathF.PI / 180f;
        float height = 2f * Distance * MathF.Tan(fov / 2f);
        if (Orthographic) return Orthographic4(height * aspect, height, -FarPlane, FarPlane);
        float f = 1f / MathF.Tan(fov / 2f), n = NearPlane, r = FarPlane;
        return new Matrix4x4(
            f / aspect, 0, 0, 0,
            0, f, 0, 0,
            0, 0, (r + n) / (n - r), -1,
            0, 0, 2f * r * n / (n - r), 0);
    }

    public void Orbit(float deltaYaw, float deltaPitch)
    {
        Yaw += deltaYaw;
        Pitch = Math.Clamp(Pitch + deltaPitch, -MaxPitch, MaxPitch);
    }

    // Turns the camera in place, as a first-person view does: the eye stays where it is and the target swings round it.
    public void Look(float deltaYaw, float deltaPitch)
    {
        Vector3 eye = Eye;
        Orbit(deltaYaw, deltaPitch);
        Target = eye - Backward * Distance;
    }

    // Moves the target along the camera's right and up axes; one pixel of drag moves it by one pixel's worth of the view at the target.
    public void Pan(float pixelsX, float pixelsY, float viewportHeight)
    {
        float perPixel = 2f * Distance * MathF.Tan(FovDegrees * MathF.PI / 360f) / MathF.Max(viewportHeight, 1f);
        Target += (-Right * pixelsX + Up * pixelsY) * perPixel;
    }

    // Moves the camera by x along its right axis, y along its up axis and z forward; the target travels with it.
    public void Fly(Vector3 movement) => Target += Right * movement.X + Up * movement.Y - Backward * movement.Z;

    // Each step of the wheel scales the distance, so zooming feels the same at every range.
    private float _zoomPending;

    /// <summary>Zooms by wheel steps over the next few frames instead of at once, which reads as a glide; <see cref="Tick"/> spends them.</summary>
    public void ZoomSmooth(float steps) => _zoomPending += steps;

    /// <summary>Advances the glide by a frame's time; true while there is still some left, so the caller knows the view is changing.</summary>
    public bool Tick(float seconds)
    {
        if (MathF.Abs(_zoomPending) < 0.002f)
        {
            _zoomPending = 0f;
            return false;
        }

        float take = _zoomPending * (1f - MathF.Exp(-seconds * 18f));
        _zoomPending -= take;
        Zoom(take);
        return true;
    }

    public void Zoom(float steps) => Distance = MathF.Max(MinDistance, Distance * MathF.Pow(0.85f, steps));

    public void Snap(ViewPreset view)
    {
        (Yaw, Pitch) = view switch
        {
            ViewPreset.Front => (0f, 0f),
            ViewPreset.Back => (MathF.PI, 0f),
            ViewPreset.Right => (MathF.PI / 2f, 0f),
            ViewPreset.Left => (-MathF.PI / 2f, 0f),
            ViewPreset.Top => (Yaw, MaxPitch),
            _ => (Yaw, -MaxPitch),
        };
    }

    public void Frame(Vector3 center, float radius)
    {
        Target = center;
        Distance = MathF.Max(MinDistance, radius / MathF.Sin(FovDegrees * MathF.PI / 360f) * 1.1f);
    }

    // The distance from a centre at which every point shows in a picture of this width to height, seen the way the camera now looks, with a little room around.
    public float DistanceToFit(Vector3 center, IReadOnlyList<Vector3> points, float aspect)
    {
        float tall = MathF.Tan(FovDegrees * MathF.PI / 360f), wide = tall * aspect, distance = MinDistance;
        Vector3 backward = Backward, right = Right, up = Up;
        foreach (Vector3 point in points)
        {
            Vector3 from = point - center;
            float aside = MathF.Max(MathF.Abs(Vector3.Dot(from, right)) / wide, MathF.Abs(Vector3.Dot(from, up)) / tall);
            distance = MathF.Max(distance, Vector3.Dot(from, backward) + aside * FitRoom);
        }

        return distance;
    }

    public void Reset()
    {
        OrbitCamera fresh = new();
        (Target, Distance, Yaw, Pitch) = (fresh.Target, fresh.Distance, fresh.Yaw, fresh.Pitch);
    }

    private static Matrix4x4 Orthographic4(float width, float height, float near, float far) => new(
        2f / width, 0, 0, 0,
        0, 2f / height, 0, 0,
        0, 0, -2f / (far - near), 0,
        0, 0, -(far + near) / (far - near), 1);
}
