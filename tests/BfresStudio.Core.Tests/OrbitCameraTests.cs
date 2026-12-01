using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class OrbitCameraTests
{
    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    [Theory]
    [InlineData(ViewPreset.Front, 0, 0, 1)]
    [InlineData(ViewPreset.Back, 0, 0, -1)]
    [InlineData(ViewPreset.Right, 1, 0, 0)]
    [InlineData(ViewPreset.Left, -1, 0, 0)]
    [InlineData(ViewPreset.Top, 0, 1, 0)]
    [InlineData(ViewPreset.Bottom, 0, -1, 0)]
    public void ASnappedViewSitsOnItsSideOfTheTarget(ViewPreset view, float x, float y, float z)
    {
        OrbitCamera camera = new() { Distance = 3f, Yaw = 0f, Pitch = 0f };
        camera.Snap(view);
        Near(new Vector3(x, y, z) * 3f, camera.Eye);
    }

    [Theory]
    [InlineData(ViewPreset.Front)]
    [InlineData(ViewPreset.Top)]
    [InlineData(ViewPreset.Bottom)]
    public void TheCameraAxesStayAnOrthonormalFrameInEveryView(ViewPreset view)
    {
        OrbitCamera camera = new();
        camera.Snap(view);
        Assert.Equal(1f, camera.Right.Length(), 4);
        Assert.Equal(1f, camera.Up.Length(), 4);
        Assert.Equal(0f, Vector3.Dot(camera.Right, camera.Up), 4);
        Assert.Equal(0f, Vector3.Dot(camera.Up, camera.Backward), 4);
    }

    [Fact]
    public void TheFrontViewKeepsWorldUpUpOnScreen() => Near(Vector3.UnitY, new OrbitCamera { Yaw = 0f, Pitch = 0f }.Up);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTargetProjectsToTheCentreOfTheScreen(bool orthographic)
    {
        OrbitCamera camera = new() { Orthographic = orthographic, Target = new Vector3(2f, 1f, -3f), Yaw = 1.1f, Pitch = 0.4f };
        Vector4 clip = Vector4.Transform(new Vector4(camera.Target, 1f), camera.View * camera.Projection(1.6f));
        Assert.Equal(0f, clip.X / clip.W, 4);
        Assert.Equal(0f, clip.Y / clip.W, 4);
        Assert.InRange(clip.Z / clip.W, -1f, 1f);
    }

    [Fact]
    public void TheOrthographicLensShowsTheSameHeightAtTheTargetAsThePerspectiveOne()
    {
        OrbitCamera camera = new() { Distance = 5f, Yaw = 0f, Pitch = 0f };
        Vector4 point = new(0f, 1f, 0f, 1f);
        Vector4 persp = Vector4.Transform(point, camera.View * camera.Projection(1f));
        camera.Orthographic = true;
        Vector4 ortho = Vector4.Transform(point, camera.View * camera.Projection(1f));
        Assert.Equal(persp.Y / persp.W, ortho.Y / ortho.W, 3);
    }

    [Theory]
    [InlineData(0.4f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    public void AFittedPictureHoldsEveryPointAndOneOfThemNearItsEdge(float aspect)
    {
        Vector3[] points = [new(-1f, 0f, -4f), new(1f, 0f, -4f), new(-1f, 2f, 4f), new(1f, 2f, 4f), new(0f, 3f, 0f)];
        Vector3 center = new(0f, 1.5f, 0f);
        OrbitCamera camera = new() { Target = center, NearPlane = 0.001f };
        camera.Distance = camera.DistanceToFit(center, points, aspect);
        Matrix4x4 viewProjection = camera.View * camera.Projection(aspect);
        float furthest = points.Select(p => Vector4.Transform(new Vector4(p, 1f), viewProjection)).Max(c => MathF.Max(MathF.Abs(c.X / c.W), MathF.Abs(c.Y / c.W)));
        Assert.Equal(1f / OrbitCamera.FitRoom, furthest, 3);
    }

    [Fact]
    public void ThePitchStopsAtThePoles()
    {
        OrbitCamera camera = new();
        camera.Orbit(0f, 10f);
        Assert.Equal(OrbitCamera.MaxPitch, camera.Pitch);
        camera.Orbit(0f, -20f);
        Assert.Equal(-OrbitCamera.MaxPitch, camera.Pitch);
    }

    [Fact]
    public void ZoomScalesTheDistanceAndNeverReachesZero()
    {
        OrbitCamera camera = new() { Distance = 10f };
        camera.Zoom(1f);
        Assert.True(camera.Distance < 10f);
        camera.Zoom(-1f);
        Assert.Equal(10f, camera.Distance, 3);
        camera.Zoom(1000f);
        Assert.True(camera.Distance >= OrbitCamera.MinDistance);
    }

    [Fact]
    public void PanMovesTheTargetAlongTheScreenAxesOnly()
    {
        OrbitCamera camera = new() { Yaw = 0f, Pitch = 0f, Distance = 4f };
        camera.Pan(100f, 0f, 800f);
        Assert.True(camera.Target.X < 0f);
        Assert.Equal(0f, camera.Target.Y, 5);
        Assert.Equal(0f, camera.Target.Z, 5);
    }
}
