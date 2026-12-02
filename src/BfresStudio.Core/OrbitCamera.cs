using System.Numerics;

namespace BfresStudio;

/// <summary>A camera that orbits a target point at a distance, with a perspective or an orthographic lens.</summary>
/// <remarks>
/// At yaw and pitch 0 the camera is on +Z. Axes come from yaw and pitch, not a world up, so top and bottom views don't degenerate. OpenGL clip space. Orthographic matches the height at the target, so
/// switching keeps the framing.
/// </remarks>
public sealed class OrbitCamera
{
    public const float MaxPitch = MathF.PI / 2f;
    public const float MinDistance = 0.01f;
    // How much wider than its contents a fitted view is, so nothing touches an edge.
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

    // A perspective copy that later camera moves don't change, for the game renderers.
    public OrbitCamera PerspectiveCopy() => new() { Target = Target, Distance = Distance, Yaw = Yaw, Pitch = Pitch, FovDegrees = FovDegrees, NearPlane = NearPlane, FarPlane = FarPlane };

    // Takes the other's view, as when a tab comes back.
    public void CopyFrom(OrbitCamera other)
    {
        (Target, Distance, Yaw, Pitch, FovDegrees, NearPlane, FarPlane, Orthographic) = (other.Target, other.Distance, other.Yaw, other.Pitch, other.FovDegrees, other.NearPlane, other.FarPlane, other.Orthographic);
    }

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

    // Turns in place like a first-person view: the eye stays and the target swings.
    public void Look(float deltaYaw, float deltaPitch)
    {
        Vector3 eye = Eye;
        Orbit(deltaYaw, deltaPitch);
        Target = eye - Backward * Distance;
    }

    // A pixel of drag moves a pixel of the view at the target.
    public void Pan(float pixelsX, float pixelsY, float viewportHeight)
    {
        float perPixel = 2f * Distance * MathF.Tan(FovDegrees * MathF.PI / 360f) / MathF.Max(viewportHeight, 1f);
        Target += (-Right * pixelsX + Up * pixelsY) * perPixel;
    }

    public void Fly(Vector3 movement) => Target += Right * movement.X + Up * movement.Y - Backward * movement.Z;

    // Each step scales the distance, so zooming feels the same at any range.
    private float _zoomPending;

    // Spread over the next frames, which reads as a glide.
    public void ZoomSmooth(float steps) => _zoomPending += steps;

    // True while some zoom is left.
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

    // The distance at which every point shows, with a little room.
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
