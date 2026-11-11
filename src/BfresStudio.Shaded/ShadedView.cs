using System.Numerics;
using OwlRenderingSharp;
using OwlRenderingSharp.Content;
using OwlRenderingSharp.Games.Oot;
using OwlRenderingSharp.Gpu;
using OwlRenderingSharp.Graph;
using Silk.NET.OpenGL;

namespace BfresStudio.Shaded;

/// <summary>Draws the opened model with the game's own shaders through Owl, the game renderer, and hands the picture to the studio's viewport.</summary>
/// <remarks>
/// Preparing runs in the background and <see cref="Status"/> says what is happening: the opened model is prepared on its own from the game's romfs, into a small pack and a prepared
/// archive of just the shader programs its materials use (it keeps its own textures and takes the rest from the romfs). Drawing is the Owl snapshot path: a neutral environment, a sky and sphere-harmonic
/// probe, two key lights placed relative to the camera, ambient occlusion, subsurface, fog and depth of field, then the game's tone map and FXAA. It is used from the GL thread only. While the
/// camera moves the picture is rendered at full size and two samples, unless the user has opted into the faster preview, which draws half size and one sample while the camera moves. Owl changes global GL state, so it is put back afterwards.
/// </remarks>
public sealed class ShadedView : IShadedProvider, IDisposable
{
    private const long SettleMilliseconds = 160;

    private readonly GL _gl;
    private readonly StudioSettings _settings;
    private readonly ShadedSettings _look;
    private int _appliedLook = -1;
    private readonly GpuDevice _device;
    private readonly CollectingDiagnostics _diagnostics = new();
    private volatile string _status = "";
    private ModelDocument? _document;
    private Task<PreparedModel>? _pack;
    private Scene? _scene;
    private ShadedFrame? _frame;
    private bool _frameIsFine;
    private bool _announced;
    private readonly System.Diagnostics.Stopwatch _still = System.Diagnostics.Stopwatch.StartNew();
    private (Matrix4x4 View, float Fov, int Width, int Height) _key;

    public ShadedView(GL gl, StudioSettings settings, ShadedSettings look)
    {
        _gl = gl;
        _settings = settings;
        _look = look;
        _device = new GpuDevice(gl);
    }

    public string Status => _status;

    public bool Busy => _pack is { IsCompleted: false } || (_announced && _scene is null && _pack is { IsFaulted: false }) || _scene is { Warming: true };

    public float Progress => _scene is { Warming: true } warming ? warming.WarmProgress : -1f;

    public string Activity => _pack is { IsCompleted: false } ? "Preparing the model for the game's renderer" : _scene is { Warming: true } warming ? $"Compiling the game's shaders for your GPU ({warming.WarmDone} of {warming.WarmTotal})" : "Compiling the game's shaders for your GPU";

    // The romfs the opened file sits in, else the first romfs path in Preferences that is a game folder.
    private string? Romfs() => (_document is null ? null : Import.ModelFiles.FindRomfs(_document.Path)) ?? _settings.RomfsPaths.FirstOrDefault(Import.ModelFiles.HasDictionaries);

    public void DocumentChanged(ModelDocument? document)
    {
        _document = document;
        _pack = null;
        _announced = false;
        DisposeScene();
        _frame = null;
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height)
    {
        if (!Ready()) return null;
        try
        {
            _scene ??= new Scene(_device, _diagnostics, _pack!.Result, _look);
            if (_scene.Warming)
            {
                // The GPU compiles a shader the first time it is drawn, and each compile stalls the window. They are drawn one material at a time, a frame apiece, so the interface keeps
                // redrawing and shows how far along it is, instead of freezing for the whole lot.
                _scene.WarmStep(ToCamera(camera));
                _status = "";
                return null;
            }

            return Draw(_scene, camera, width, height);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            DisposeScene();
            _pack = Task.FromException<PreparedModel>(e);
            _status = $"Could not draw the model: {e.Message}";
            return null;
        }
        finally
        {
            ResetState();
        }
    }

    public void Dispose() => DisposeScene();

    // True when everything needed to draw exists; otherwise the status says what is missing or being made.
    private bool Ready()
    {
        if (_document is null)
        {
            _status = "Open a model to see it shaded.";
            return false;
        }

        if (Romfs() is not { } romfs)
        {
            _status = "Add the game's romfs folder in Preferences > Game to use Shaded.";
            return false;
        }

        if (_pack is null)
        {
            string path = _document.Path;
            IReadOnlyList<string> sources = _settings.RomfsPaths;
            _status = "Preparing the model for the game's renderer";
            Progress<string> stage = new(step => _status = step);
            _pack = Task.Run(() => ShaderCache.PrepareModel(romfs, path, sources, stage));
        }

        if (!_pack.IsCompleted) return false;
        if (_pack.IsFaulted)
        {
            if (!_status.StartsWith("Could not")) _status = $"Could not prepare the model: {_pack.Exception!.GetBaseException().Message}";
            return false;
        }

        // The GPU compiles the shaders the first time they are drawn, which pauses the window for a few seconds. One frame is spent saying so before it starts.
        if (_scene is null && !_announced)
        {
            _announced = true;
            _status = "The window pauses for a few seconds while the GPU compiles them.";
            return false;
        }

        return true;
    }

    // With the faster preview on, a moving camera gets a picture at half the size in each direction and one sample a pixel, which the viewport stretches; once the camera has been still for a moment
    // the full-size, two-sample picture replaces it and is kept until something changes. With it off every picture is full size.
    private ShadedFrame Draw(Scene scene, OrbitCamera orbit, int width, int height)
    {
        width = Math.Max(width, 16);
        height = Math.Max(height, 16);
        if (_appliedLook != _look.Version)
        {
            scene.Apply(_look);
            _appliedLook = _look.Version;
            _key = default;
        }

        var key = (orbit.View, orbit.FovDegrees, width, height);
        bool changed = key != _key || _frame is null;
        if (changed)
        {
            _key = key;
            _still.Restart();
        }

        bool settled = !changed && _still.ElapsedMilliseconds >= SettleMilliseconds;
        if (!changed && (_frameIsFine || !settled)) return _frame!;
        Camera camera = ToCamera(orbit);
        // Full quality is the default; the cheaper moving picture is something the user opts into.
        bool cheap = _settings.FastShadedPreview && !settled;
        int w = cheap ? Math.Max(16, width / 2) : width, h = cheap ? Math.Max(16, height / 2) : height;
        _frame = new ShadedFrame(w, h, scene.Render(camera, w, h, cheap ? 1 : 2));
        _frameIsFine = !cheap;
        if (_diagnostics.Snapshot().Count(d => d.Severity == DiagnosticSeverity.Error) is > 0 and int errors) _status = $"Drawn with {errors} renderer error(s); see the log.";
        else _status = "";
        return _frame;
    }

    private static Camera ToCamera(OrbitCamera orbit) => new()
    {
        Eye = orbit.Eye,
        Target = orbit.Target,
        Up = orbit.Up,
        FovRadians = float.DegreesToRadians(orbit.FovDegrees),
        NearPlane = MathF.Max(orbit.NearPlane, 0.01f),
        FarPlane = orbit.FarPlane,
    };

    // Owl turns on zero-to-one depth and leaves its own targets and states bound; the studio's passes assume the OpenGL defaults.
    private void ResetState()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.ClipControl(ClipControlOrigin.LowerLeft, ClipControlDepth.NegativeOneToOne);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.Blend);
        _gl.Disable(EnableCap.FramebufferSrgb);
        _gl.DepthMask(true);
        _gl.ColorMask(true, true, true, true);
        _gl.DepthFunc(DepthFunction.Less);
        _gl.PolygonMode(TriangleFace.FrontAndBack, Silk.NET.OpenGL.PolygonMode.Fill);
        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
    }

    private void DisposeScene()
    {
        _appliedLook = -1;
        _scene?.Dispose();
        _scene = null;
    }

    /// <summary>Everything Owl holds for one opened model: its content, resources, light probes and drawer.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly ContentSet _content;
        private readonly RenderServices _services;
        private readonly ModelResources _model;
        private readonly OotBlockProfile _profile;
        private readonly ModelDrawer _drawer;
        private SkyProbe _probe;
        private readonly GpuDevice _device;
        private SnapshotScene _scene;
        private PostSettings _post;
        private OotEnvironment _environment = OotEnvironment.Neutral;
        private float _keyPower, _wetness, _reflections = -1f;

        public Scene(GpuDevice device, CollectingDiagnostics diagnostics, PreparedModel prepared, ShadedSettings look)
        {
            _device = device;
            _content = new ContentSet(diagnostics);
            _content.AddPack(prepared.Pack);
            _content.AddShaders("Model", prepared.Shaders);
            _services = new RenderServices(device, _content);
            _model = new ModelResourcesBuilder(_services).Build(prepared.Name);
            OotEnvironment environment = _environment;
            _profile = new OotBlockProfile(new OotBlockLayouts(), environment);
            _drawer = new ModelDrawer(_services, _profile);

            (Vector3 skyForProbe, _) = OotLights.ProbeSky(environment, 0f, 0.7f);
            (_, Vector3 groundForProbe) = OotLights.SkyColors(environment);
            Vector3 up = skyForProbe * 0.3f, down = groundForProbe * 0.25f * 0.3f;
            _drawer.SetLightProbes(ShProbe.Entry(ShProbe.Project(d => SkyProbe.Blend(up, down, d))));

            _probe = BuildProbe(environment, look.Reflections);
            _post = OotPost.From(environment.Palette);
            _scene = new SnapshotScene(null, null, OotLights.ToSun(environment), 20f, _probe.Textures, 1f, 0.15f, ["Mt_Skin", "Mt_Face"], new SubsurfacePass.Settings(Strength: 0.5f), OotAtmosphere.Fog(environment.Palette, 1f), OotAtmosphere.Focus(2));
            _reflections = look.Reflections;
            _warmMaterials = [.. _model.Shapes.Select(s => s.MaterialIndex).Distinct().Order()];
            Apply(look);
        }

        // The controls that need no rebuild: the profile's sun, the wetness written into the materials, the light power, and the scene's occlusion, scatter and fog and the post chain's exposure.
        // The sky the reflections see, scaled by the reflection strength: skin reflecting a full-strength sky glints in patches where its occlusion map is bright.
        private SkyProbe BuildProbe(OotEnvironment environment, float reflections)
        {
            (_, Vector3 ground) = OotLights.SkyColors(environment);
            (Vector3 probeSky, SkySun sun) = OotLights.ProbeSky(environment, 5f * reflections, 0.7f);
            return new SkyProbe(_services, probeSky * reflections, ground * 0.25f * reflections, sun, null);
        }

        public void Apply(ShadedSettings look)
        {
            if (look.SunAzimuth != _environment.SunAzimuth || look.SunElevation != _environment.SunElevation || look.Reflections != _reflections)
            {
                _environment = _environment with { SunAzimuth = look.SunAzimuth, SunElevation = look.SunElevation };
                _profile.Environment = _environment;
                _probe.Dispose();
                _probe = BuildProbe(_environment, look.Reflections);
                _reflections = look.Reflections;
                _scene = _scene with { ToSun = OotLights.ToSun(_environment), Textures = _probe.Textures };
            }

            _profile.SunScale = look.SunStrength;
            if (look.Wetness != _wetness)
            {
                _wetness = look.Wetness;
                _profile.Wetness = _wetness;
                WetnessControl.Apply(_model, _wetness);
            }

            _keyPower = look.KeyLight;
            _post = OotPost.From(_environment.Palette, look.Exposure);
            _scene = _scene with
            {
                OcclusionStrength = look.Occlusion,
                Subsurface = look.Subsurface > 0f ? new SubsurfacePass.Settings(Strength: look.Subsurface) : null,
                Fog = OotAtmosphere.Fog(_environment.Palette, look.FogDensity),
            };
        }

        private int _warmStep;
        private readonly int[] _warmMaterials;

        public bool Warming => _warmStep < _warmMaterials.Length;

        public int WarmDone => _warmStep;

        public int WarmTotal => _warmMaterials.Length;

        public float WarmProgress => _warmMaterials.Length == 0 ? 1f : (float)_warmStep / _warmMaterials.Length;

        /// <summary>Draws one material's shapes into a tiny picture so the GPU compiles the programs for it, and the screen effects the first time.</summary>
        public void WarmStep(Camera camera)
        {
            int material = _warmMaterials[_warmStep++];
            ModelResources part = new(_model.Name, _model.Skeleton, [.. _model.Shapes.Where(s => s.MaterialIndex == material)], _model.Materials);
            Render(camera, 32, 32, 1, part);
        }

        public byte[] Render(Camera camera, int width, int height, int supersample, ModelResources? only = null)
        {
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Eye), right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY)), up = Vector3.Cross(right, forward);
            Vector3 white = Vector3.One * _keyPower;
            float d = Vector3.Distance(camera.Eye, camera.Target);
            _drawer.SetClusterLights([
                new ClusterLight(camera.Target - forward * d * 0.8f - right * d * 0.4f + up * d * 0.4f, white, 20f),
                new ClusterLight(camera.Target - forward * d * 0.8f + right * d * 0.5f - up * d * 0.1f, white * 0.3f, 20f)]);
            return ModelSnapshot.RenderSmooth(_device, _drawer, only ?? _model, camera, width, height, new Vector4(0f, 0f, 0f, 1f), _scene, _post, supersample, true, null, true);
        }

        public void Dispose()
        {
            _probe.Dispose();
            _drawer.Dispose();
            _model.Dispose();
            _services.Dispose();
            _content.Dispose();
        }
    }
}
