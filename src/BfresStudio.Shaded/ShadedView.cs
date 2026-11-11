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
/// Preparing is slow, so it runs in the background and <see cref="Status"/> says what is happening: first the game's shaders, once, from the romfs in the settings; then the opened model, which
/// is prepared into a small pack of its own (it keeps its own textures and takes the rest from the romfs). Drawing is the Owl snapshot path: a neutral environment, a sky and sphere-harmonic
/// probe, two key lights placed relative to the camera, ambient occlusion, subsurface, fog and depth of field, then the game's tone map and FXAA. It is used from the GL thread only. While the
/// camera moves the picture is rendered at one sample a pixel so dragging stays responsive, and the next still frame renders it at two. Owl changes global GL state, so it is put back afterwards.
/// </remarks>
public sealed class ShadedView : IShadedProvider, IDisposable
{
    private const float KeyPower = 6f;

    private readonly GL _gl;
    private readonly StudioSettings _settings;
    private readonly GpuDevice _device;
    private readonly CollectingDiagnostics _diagnostics = new();
    private volatile string _status = "";
    private volatile bool _preparingShaders;
    private volatile string? _failedRomfs;
    private ModelDocument? _document;
    private Task<(string Pack, string Name)>? _pack;
    private Scene? _scene;
    private ShadedFrame? _frame;
    private bool _frameIsFine;
    private (Matrix4x4 View, float Fov, int Width, int Height) _key;

    public ShadedView(GL gl, StudioSettings settings)
    {
        _gl = gl;
        _settings = settings;
        _device = new GpuDevice(gl);
    }

    public string Status => _status;

    public bool ShadersReady => File.Exists(ShaderCache.ModelShaders);

    // Starts preparing the game's shaders from the given romfs; it happens on its own the first time Shaded is drawn. A failure is remembered for that folder so it is not retried every frame.
    private void PrepareShaders(string romfs)
    {
        _preparingShaders = true;
        _failedRomfs = null;
        _status = "Preparing the game's shaders, once: this takes about a minute.";
        Progress<string> progress = new(model => _status = $"Preparing the game's shaders, once: {model}");
        Task.Run(() => ShaderCache.PrepareShaders(romfs, progress)).ContinueWith(task =>
        {
            if (task.IsFaulted)
            {
                _failedRomfs = romfs;
                _status = $"Could not prepare the shaders: {task.Exception!.GetBaseException().Message}";
            }
            else _status = "";

            _preparingShaders = false;
        });
    }

    // The romfs the opened file sits in, else the first dictionary source in Preferences that is a game folder.
    private string? Romfs() => (_document is null ? null : Import.ModelFiles.FindRomfs(_document.Path)) ?? _settings.DictionarySources.FirstOrDefault(Import.ModelFiles.HasDictionaries);

    public void DocumentChanged(ModelDocument? document)
    {
        _document = document;
        _pack = null;
        DisposeScene();
        _frame = null;
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height)
    {
        if (!Ready()) return null;
        try
        {
            _scene ??= new Scene(_device, _diagnostics, _pack!.Result.Pack, _pack.Result.Name);
            return Draw(_scene, camera, width, height);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            DisposeScene();
            _pack = Task.FromException<(string, string)>(e);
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
        if (_preparingShaders) return false;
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

        if (!ShadersReady)
        {
            if (_failedRomfs != romfs) PrepareShaders(romfs);
            return false;
        }

        if (_pack is null)
        {
            string path = _document.Path;
            IReadOnlyList<string> sources = _settings.DictionarySources;
            _status = "Preparing the model for the game's renderer...";
            _pack = Task.Run(() => ShaderCache.PrepareModel(romfs, path, sources));
        }

        if (!_pack.IsCompleted) return false;
        if (_pack.IsFaulted)
        {
            if (!_status.StartsWith("Could not")) _status = $"Could not prepare the model: {_pack.Exception!.GetBaseException().Message}";
            return false;
        }

        if (_scene is null && _status.StartsWith("Preparing")) _status = "";
        return true;
    }

    private ShadedFrame Draw(Scene scene, OrbitCamera orbit, int width, int height)
    {
        width = Math.Max(width, 16);
        height = Math.Max(height, 16);
        var key = (orbit.View, orbit.FovDegrees, width, height);
        bool moving = key != _key || _frame is null;
        if (!moving && _frameIsFine) return _frame!;
        _key = key;
        Camera camera = new()
        {
            Eye = orbit.Eye,
            Target = orbit.Target,
            Up = orbit.Up,
            FovRadians = float.DegreesToRadians(orbit.FovDegrees),
            NearPlane = MathF.Max(orbit.NearPlane, 0.01f),
            FarPlane = orbit.FarPlane,
        };
        _frame = new ShadedFrame(width, height, scene.Render(camera, width, height, moving ? 1 : 2));
        _frameIsFine = !moving;
        if (_diagnostics.Snapshot().Count(d => d.Severity == DiagnosticSeverity.Error) is > 0 and int errors) _status = $"Drawn with {errors} renderer error(s); see the log.";
        else _status = "";
        return _frame;
    }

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
        private readonly SkyProbe _probe;
        private readonly GpuDevice _device;
        private readonly SnapshotScene _scene;
        private readonly PostSettings _post;
        private readonly Vector3 _toSun;

        public Scene(GpuDevice device, CollectingDiagnostics diagnostics, string pack, string name)
        {
            _device = device;
            _content = new ContentSet(diagnostics);
            _content.AddPack(pack);
            _content.AddShaders("Model", ShaderCache.ModelShaders);
            _services = new RenderServices(device, _content);
            _model = new ModelResourcesBuilder(_services).Build(name);
            OotEnvironment environment = OotEnvironment.Neutral;
            _profile = new OotBlockProfile(new OotBlockLayouts(), environment);
            _drawer = new ModelDrawer(_services, _profile);

            (Vector3 skyForProbe, _) = OotLights.ProbeSky(environment, 0f, 0.7f);
            (_, Vector3 groundForProbe) = OotLights.SkyColors(environment);
            Vector3 up = skyForProbe * 0.3f, down = groundForProbe * 0.25f * 0.3f;
            _drawer.SetLightProbes(ShProbe.Entry(ShProbe.Project(d => SkyProbe.Blend(up, down, d))));

            (Vector3 sky, Vector3 ground) = OotLights.SkyColors(environment);
            (Vector3 probeSky, SkySun sun) = OotLights.ProbeSky(environment, 5f, 0.7f);
            _probe = new SkyProbe(_services, probeSky, ground * 0.25f, sun, null);
            _toSun = OotLights.ToSun(environment);
            _post = OotPost.From(environment.Palette);
            _scene = new SnapshotScene(null, null, _toSun, 20f, _probe.Textures, 1f, 0.15f, ["Mt_Skin", "Mt_Face"], new SubsurfacePass.Settings(Strength: 0.5f), OotAtmosphere.Fog(environment.Palette, 1f), OotAtmosphere.Focus(2));
            _ = sky;
        }

        public byte[] Render(Camera camera, int width, int height, int supersample)
        {
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Eye), right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY)), up = Vector3.Cross(right, forward);
            Vector3 white = Vector3.One * KeyPower;
            float d = Vector3.Distance(camera.Eye, camera.Target);
            _drawer.SetClusterLights([
                new ClusterLight(camera.Target - forward * d * 0.8f - right * d * 0.4f + up * d * 0.4f, white, 20f),
                new ClusterLight(camera.Target - forward * d * 0.8f + right * d * 0.5f - up * d * 0.1f, white * 0.3f, 20f)]);
            return ModelSnapshot.RenderSmooth(_device, _drawer, _model, camera, width, height, new Vector4(0f, 0f, 0f, 1f), _scene, _post, supersample, true, null, true);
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
