using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class NavigationTests
{
    private static readonly StudioSettings Defaults = new();

    private static NavigationInput Input(MouseButtons buttons = MouseButtons.None, KeyModifiers modifiers = KeyModifiers.None, Vector2 delta = default, float wheel = 0f, Vector3 fly = default, bool dragging = true)
        => new(delta, wheel, buttons, modifiers, fly, 800f, 0.1f, true, dragging);

    private static (OrbitCamera Camera, OrbitCamera Before) Run(INavigationStyle style, NavigationInput input)
    {
        OrbitCamera camera = new(), before = new();
        style.Apply(camera, input, Defaults);
        return (camera, before);
    }

    [Fact]
    public void BlenderOrbitsWithTheMiddleButton()
    {
        var (camera, before) = Run(new BlenderNavigation(), Input(MouseButtons.Middle, delta: new Vector2(20, 0)));
        Assert.NotEqual(before.Yaw, camera.Yaw);
        Assert.Equal(before.Target, camera.Target);
    }

    [Fact]
    public void BlenderOrbitsWithTheRightButtonToo()
    {
        var (camera, before) = Run(new BlenderNavigation(), Input(MouseButtons.Right, delta: new Vector2(20, 0)));
        Assert.NotEqual(before.Yaw, camera.Yaw);
    }

    [Fact]
    public void BlenderPansWithShiftAndTheMiddleButton()
    {
        var (camera, before) = Run(new BlenderNavigation(), Input(MouseButtons.Middle, KeyModifiers.Shift, new Vector2(20, 0)));
        Assert.NotEqual(before.Target, camera.Target);
        Assert.Equal(before.Yaw, camera.Yaw);
    }

    [Fact]
    public void BlenderDoesNotMoveTheCameraWithoutAButtonHeld()
    {
        var (camera, before) = Run(new BlenderNavigation(), Input(MouseButtons.None, delta: new Vector2(40, 40)));
        Assert.Equal(before.Yaw, camera.Yaw);
        Assert.Equal(before.Target, camera.Target);
        Assert.Equal(before.Distance, camera.Distance);
    }

    [Fact]
    public void UnityOrbitsWithAltAndTheLeftButtonButNotWithTheMiddleButton()
    {
        var (orbited, before) = Run(new UnityNavigation(), Input(MouseButtons.Left, KeyModifiers.Alt, new Vector2(20, 0)));
        Assert.NotEqual(before.Yaw, orbited.Yaw);
        var (panned, _) = Run(new UnityNavigation(), Input(MouseButtons.Middle, delta: new Vector2(20, 0)));
        Assert.Equal(before.Yaw, panned.Yaw);
        Assert.NotEqual(before.Target, panned.Target);
    }

    [Fact]
    public void UnityZoomsWithAltAndTheRightButton()
    {
        var (camera, before) = Run(new UnityNavigation(), Input(MouseButtons.Right, KeyModifiers.Alt, new Vector2(0, -30)));
        Assert.NotEqual(before.Distance, camera.Distance);
        Assert.Equal(before.Target, camera.Target);
    }

    [Fact]
    public void UnityRightButtonTurnsTheCameraInPlace()
    {
        OrbitCamera camera = new();
        Vector3 eye = camera.Eye;
        new UnityNavigation().Apply(camera, Input(MouseButtons.Right, delta: new Vector2(60, 25)), Defaults);
        Assert.True(Vector3.Distance(eye, camera.Eye) < 1e-4f);
        Assert.NotEqual(new OrbitCamera().Yaw, camera.Yaw);
    }

    [Fact]
    public void UnityWheelChangesTheFlySpeedWhileTheRightButtonIsHeld()
    {
        StudioSettings settings = new();
        OrbitCamera camera = new();
        float before = settings.FlySpeed, distance = camera.Distance;
        new UnityNavigation().Apply(camera, Input(MouseButtons.Right, wheel: 2f), settings);
        camera.Tick(1f);
        Assert.True(settings.FlySpeed > before);
        Assert.Equal(distance, camera.Distance);
    }

    [Fact]
    public void UnityFliesForwardWhenTheForwardKeyIsHeld()
    {
        OrbitCamera camera = new();
        float before = Vector3.Distance(camera.Eye, Vector3.Zero);
        new UnityNavigation().Apply(camera, Input(MouseButtons.Right, fly: new Vector3(0, 0, 1)), Defaults);
        Assert.True(Vector3.Distance(camera.Eye, Vector3.Zero) < before);
    }

    [Fact]
    public void UnityAsksForTheFlyKeysOnlyWhileTheRightButtonIsHeld()
    {
        UnityNavigation style = new();
        Assert.True(style.WantsFlyKeys(Input(MouseButtons.Right)));
        Assert.False(style.WantsFlyKeys(Input(MouseButtons.Right, KeyModifiers.Alt)));
        Assert.False(style.WantsFlyKeys(Input(MouseButtons.Middle)));
        Assert.False(new BlenderNavigation().WantsFlyKeys(Input(MouseButtons.Right)));
    }

    [Theory]
    [InlineData(NavigationStyle.Blender)]
    [InlineData(NavigationStyle.Unity)]
    public void TheWheelZoomsInEitherStyleAndInvertZoomReversesIt(NavigationStyle which)
    {
        INavigationStyle style = NavigationStyles.For(which);
        OrbitCamera plain = new(), inverted = new();
        style.Apply(plain, Input(wheel: 1f, dragging: false), new StudioSettings());
        style.Apply(inverted, Input(wheel: 1f, dragging: false), new StudioSettings { InvertZoom = true });
        plain.Tick(1f);
        inverted.Tick(1f);
        Assert.True(plain.Distance < new OrbitCamera().Distance);
        Assert.True(inverted.Distance > new OrbitCamera().Distance);
    }

    [Fact]
    public void AHigherOrbitSensitivityTurnsTheCameraFurther()
    {
        OrbitCamera slow = new(), fast = new();
        NavigationInput input = Input(MouseButtons.Middle, delta: new Vector2(10, 0));
        new BlenderNavigation().Apply(slow, input, new StudioSettings { OrbitSensitivity = 0.5f });
        new BlenderNavigation().Apply(fast, input, new StudioSettings { OrbitSensitivity = 2f });
        Assert.True(MathF.Abs(fast.Yaw - 0.55f) > MathF.Abs(slow.Yaw - 0.55f));
    }

    [Fact]
    public void EveryStyleListsItsControls()
    {
        foreach (NavigationStyle style in Enum.GetValues<NavigationStyle>())
        {
            Assert.NotEmpty(NavigationBindings.For(style));
            Assert.False(string.IsNullOrWhiteSpace(NavigationBindings.Hint(style)));
        }
    }
}
