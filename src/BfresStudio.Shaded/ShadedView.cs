using System.Numerics;
using OwlRenderingSharp;
using BfShaderSharp.Pack.Records;
using OwlRenderingSharp.Content;
using OwlRenderingSharp.Content.Geometry;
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
        Repack();
    }

    // The model is prepared again the next time something is drawn.
    private void Repack()
    {
        _pack = null;
        _packed = null;
        _announced = false;
        DisposeScene();
        _frame = null;
    }

    // What the prepared pack holds, by name, so an edit can be told apart: one the pack already covers (deleting or hiding things, bringing them back) only changes what is drawn, and
    // one it does not (a new object, material, texture or skeleton, a rename) has the model prepared again from the file as it is now.
    private sealed record Packed(Dictionary<string, (int Vertices, string Material)> Shapes, Dictionary<string, string> Materials, string Skeleton, HashSet<string> Textures)
    {
        public static Packed Of(ModelDocument document)
        {
            ModelData model = document.Models.Count > 0 ? document.Models[0] : new ModelData("", [], []);
            return new Packed(
                model.Shapes.GroupBy(s => s.Name).ToDictionary(g => g.Key, g => (g.First().VertexCount, MaterialName(model, g.First().MaterialIndex))),
                model.Materials.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => Signature(g.First())),
                string.Join('|', model.Skeleton.Select(b => $"{b.Name}:{b.Parent}:{b.Position}:{b.RotationDegrees}:{b.Scale}")),
                [.. document.Textures.Select(t => $"{t.Name}:{t.Width}x{t.Height}:{t.Format}")]);
        }

        private static string MaterialName(ModelData model, int index) => (uint)index < (uint)model.Materials.Count ? model.Materials[index].Name : "";

        private static string Signature(MaterialData m) =>
            $"{m.ShaderArchive}|{m.ShadingModel}|{string.Join(',', m.Options.Select(o => o.Key + "=" + o.Value))}|{string.Join(',', m.Textures.Select(t => t.Sampler + "=" + t.Texture))}|{m.ParameterCount}|{m.RenderInfoCount}";

        /// <summary>True when everything in <paramref name="now"/> is in this pack.</summary>
        public bool Covers(Packed now) =>
            now.Skeleton == Skeleton && now.Textures.IsSubsetOf(Textures)
            && now.Materials.All(m => Materials.TryGetValue(m.Key, out string? sig) && sig == m.Value)
            && now.Shapes.All(s => Shapes.TryGetValue(s.Key, out var have) && have == s.Value);
    }

    private Packed? _packed;

    public void DocumentEdited(ModelDocument document)
    {
        _document = document;
        if (_pack is null) return;
        if (_packed is { } packed && !packed.Covers(Packed.Of(document)))
        {
            Repack();
            return;
        }

        _hiddenVersion++;
        // The pictures kept for the grid were drawn with shapes that may be gone (or back).
        _previews.Clear();
    }

    private IReadOnlyCollection<int> _hidden = [];
    private int _hiddenVersion, _hiddenApplied = -1;

    public void SetHiddenMaterials(IReadOnlyCollection<int> materials)
    {
        if (materials.Count == _hidden.Count && materials.All(_hidden.Contains)) return;
        _hidden = materials;
        _hiddenVersion++;
    }

    // The names of the shapes the document has now and of its hidden materials: the scene draws the pack's shapes that are in the first set and whose material is not in the second.
    private (HashSet<string> Shapes, HashSet<string> Hidden) Visibility()
    {
        ModelData? model = _document is { Models.Count: > 0 } ? _document.Models[0] : null;
        if (model is null) return ([], []);
        return ([.. model.Shapes.Select(s => s.Name)], [.. _hidden.Where(i => (uint)i < (uint)model.Materials.Count).Select(i => model.Materials[i].Name)]);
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

    private const int PreviewSize = 192;
    private const long PreviewSettleMilliseconds = 350;
    private readonly Dictionary<(string Material, PreviewShape Shape), (int Look, ShadedFrame Frame)> _previews = [];
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private int _lookSeen = -1;
    private long _lookChangedAt, _lastPreviewAt;

    // One picture per material, kept. While the lighting sliders move the old picture stays up; once they have been still for a moment it is redrawn once. Warming the shaders is shared with the
    // viewport: whichever asks first spends the frame on the next material.
    public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (_document is null || model != 0 || model >= _document.Models.Count || (uint)material >= (uint)_document.Models[0].Materials.Count) return null;
        string materialName = _document.Models[0].Materials[material].Name;
        if (_look.Version != _lookSeen)
        {
            _lookSeen = _look.Version;
            _lookChangedAt = _clock.ElapsedMilliseconds;
        }

        _previews.TryGetValue((materialName, shape), out var cached);
        if (cached.Frame is not null && (cached.Look == _look.Version || _clock.ElapsedMilliseconds - _lookChangedAt < PreviewSettleMilliseconds)) return cached.Frame;
        // The thumbnails of a whole grid ask in one frame; each frame draws at most one so the interface never stalls.
        if (!Ready() || _clock.ElapsedMilliseconds - _lastPreviewAt < 12) return cached.Frame;
        // A material no shape uses (after an import that replaced the objects) has nothing to show as a mesh, so it is drawn as a sphere on any shape's vertex layout.
        bool used = _document.Models[model].Shapes.Any(s => s.MaterialIndex == material && s.Indices.Length > 0);
        if (!used) shape = PreviewShape.Sphere;
        if ((PreviewCamera(_document.Models[model], material) ?? (_document.Models[model].Shapes.Count > 0 ? Fallback : null)) is not { } camera)
        {
            _status = "No shape uses this material.";
            return null;
        }

        try
        {
            _scene ??= new Scene(_device, _diagnostics, _pack!.Result, _look);
            if (_scene.Warming)
            {
                _scene.WarmStep(camera);
                _status = "";
                return cached.Frame;
            }

            if (_appliedLook != _look.Version)
            {
                _scene.Apply(_look);
                _appliedLook = _look.Version;
                _key = default;
            }

            int packed = _scene.MaterialIndexOf(materialName);
            if (packed < 0) return cached.Frame;
            ShadedFrame frame = new(PreviewSize, PreviewSize, _scene.RenderMaterial(camera, PreviewSize, packed, shape, Visibility().Shapes));
            _previews[(materialName, shape)] = (_look.Version, frame);
            _lastPreviewAt = _clock.ElapsedMilliseconds;
            return frame;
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

    private static readonly Camera Fallback = new() { Eye = new Vector3(0f, 0f, 3f), Target = Vector3.Zero, Up = Vector3.UnitY, FovRadians = float.DegreesToRadians(30f), NearPlane = 0.1f, FarPlane = 10f };

    // A three-quarter view from the front, right and above, at the distance that fits the shapes' bounding sphere.
    private static Camera? PreviewCamera(ModelData model, int material)
    {
        List<ShapeData> shapes = [.. model.Shapes.Where(s => s.MaterialIndex == material && s.Indices.Length > 0)];
        if (shapes.Count == 0) return null;
        Vector3 min = shapes.Select(s => s.Min).Aggregate(Vector3.Min), max = shapes.Select(s => s.Max).Aggregate(Vector3.Max);
        Vector3 center = (min + max) / 2f;
        float radius = MathF.Max((max - min).Length() / 2f, 1e-3f), fov = float.DegreesToRadians(30f), distance = radius / MathF.Sin(fov / 2f) * 1.05f;
        return new Camera
        {
            Eye = center + Vector3.Normalize(new Vector3(0.55f, 0.4f, 1f)) * distance,
            Target = center,
            Up = Vector3.UnitY,
            FovRadians = fov,
            NearPlane = MathF.Max(distance * 0.1f, 0.01f),
            FarPlane = distance + radius * 3f,
        };
    }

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
            // A model with edits that are not saved is prepared from the file as it would be written; the pack then holds exactly what the document shows.
            byte[]? edited = _document.Editor is { Dirty: true } editor ? editor.Write() : null;
            _packed = Packed.Of(_document);
            _status = "Preparing the model for the game's renderer";
            Progress<string> stage = new(step => _status = step);
            _pack = Task.Run(() => ShaderCache.PrepareModel(romfs, path, sources, stage, edited));
        }

        if (!_pack.IsCompleted) return false;
        if (_pack.IsFaulted)
        {
            if (!_status.StartsWith("Could not")) _status = $"Could not prepare the model: {_pack.Exception!.GetBaseException().Message}";
            return false;
        }

        // The GPU compiles the shaders the first time they are drawn. One frame is spent showing the progress card before the scene is built, so the card is already up when the first compile begins.
        if (_scene is null && !_announced)
        {
            _announced = true;
            _status = "";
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

        if (_hiddenApplied != _hiddenVersion)
        {
            (HashSet<string> shapes, HashSet<string> hidden) = Visibility();
            scene.Hide(hidden, shapes);
            _hiddenApplied = _hiddenVersion;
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
        _hiddenApplied = -1;
        _previews.Clear();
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

        private readonly Dictionary<int, (ModelResources Part, Camera Camera)?> _spheres = [];
        private readonly List<GpuGeometry> _sphereGeometry = [];

        /// <summary>One material drawn alone, square: on a sphere in its own shader program, or as the shapes that use it, from <paramref name="meshCamera"/>.</summary>
        private ModelResources? _visible;

        /// <summary>Leaves the shapes of these materials out of the pictures <see cref="Render"/> draws by default.</summary>
        public void Hide(IReadOnlySet<string> hiddenMaterials, IReadOnlySet<string> shapes) =>
            _visible = hiddenMaterials.Count == 0 && _model.Shapes.All(s => shapes.Contains(s.Name))
                ? null
                : new ModelResources(_model.Name, _model.Skeleton, [.. _model.Shapes.Where(s => shapes.Contains(s.Name) && !hiddenMaterials.Contains(MaterialName(s.MaterialIndex)))], _model.Materials);

        // The prepared model names its materials "<model>/<material>"; the document knows them by the part after the slash.
        private string MaterialName(int index)
        {
            string full = _model.Materials[index].Name, prefix = _model.Name + "/";
            return full.StartsWith(prefix, StringComparison.Ordinal) ? full[prefix.Length..] : full;
        }

        /// <summary>The position in the prepared model of the material of this name, or -1.</summary>
        public int MaterialIndexOf(string name)
        {
            for (int i = 0; i < _model.Materials.Count; i++)
                if (MaterialName(i) == name) return i;
            return -1;
        }

        public byte[] RenderMaterial(Camera meshCamera, int size, int material, PreviewShape shape, IReadOnlySet<string> shapes)
        {
            if (shape == PreviewShape.Sphere && Sphere(material) is { } sphere) return Render(sphere.Camera, size, size, 2, sphere.Part);
            ModelResources part = new(_model.Name, _model.Skeleton, [.. _model.Shapes.Where(s => s.MaterialIndex == material && shapes.Contains(s.Name))], _model.Materials);
            return Render(meshCamera, size, size, 2, part);
        }

        // The sphere is built once for a material, from the geometry layout of the first shape that uses it, and drawn through the same material resources, so the programs are the ones already compiled.
        private (ModelResources Part, Camera Camera)? Sphere(int material)
        {
            if (_spheres.TryGetValue(material, out var built)) return built;
            ShapeResources? source = _model.Shapes.FirstOrDefault(s => s.MaterialIndex == material) ?? _model.Shapes.FirstOrDefault();
            if (source is null) return _spheres[material] = null;
            ProgramEntry program = _model.Materials[material].Program;
            ShapeGeometry template = ShapeGeometryBuilder.Build(source.Record, program.Attributes, key => _content.Bytes(key));
            const float radius = 0.5f;
            GpuGeometry geometry = new(_device, "preview sphere", PreviewSphere.Build(template, program.Attributes, radius));
            _sphereGeometry.Add(geometry);
            ShapeResources shape = new("preview sphere", source.Record, geometry, material, source.BoneIndex);
            int firstMatrix = 0;
            if (program.Attributes.TryGetValue("_i0", out int location) && template.Locations.ToList().IndexOf(location) is var slot and >= 0 && template.VertexCount > 0)
                firstMatrix = (int)BitConverter.ToUInt32(template.Vertices, slot * 16);
            SkeletonRecord skeleton = _model.Skeleton;
            Matrix4x4 placement = PreviewSphere.Placement(source.Record.SkinCount, source.BoneIndex, firstMatrix, BindPose.Worlds(skeleton), skeleton.InverseMatrices.Count, skeleton.MatrixToBone);
            Vector3 center = Vector3.Transform(Vector3.Zero, placement);
            float scale = MathF.Max(new Vector3(placement.M11, placement.M12, placement.M13).Length(), 1e-4f), size = radius * scale, fov = float.DegreesToRadians(30f), distance = size / MathF.Sin(fov / 2f) * 1.05f;
            Camera camera = new()
            {
                Eye = center + Vector3.Normalize(new Vector3(0.3f, 0.25f, 1f)) * distance,
                Target = center,
                Up = Vector3.UnitY,
                FovRadians = fov,
                NearPlane = MathF.Max(distance * 0.1f, 0.01f),
                FarPlane = distance + size * 3f,
            };
            return _spheres[material] = (new ModelResources("preview sphere", skeleton, [shape], _model.Materials), camera);
        }

        public byte[] Render(Camera camera, int width, int height, int supersample, ModelResources? only = null)
        {
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Eye), right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY)), up = Vector3.Cross(right, forward);
            Vector3 white = Vector3.One * _keyPower;
            float d = Vector3.Distance(camera.Eye, camera.Target);
            _drawer.SetClusterLights([
                new ClusterLight(camera.Target - forward * d * 0.8f - right * d * 0.4f + up * d * 0.4f, white, 20f),
                new ClusterLight(camera.Target - forward * d * 0.8f + right * d * 0.5f - up * d * 0.1f, white * 0.3f, 20f)]);
            return ModelSnapshot.RenderSmooth(_device, _drawer, only ?? _visible ?? _model, camera, width, height, new Vector4(0f, 0f, 0f, 1f), _scene, _post, supersample, true, null, true);
        }

        public void Dispose()
        {
            foreach (GpuGeometry geometry in _sphereGeometry) geometry.Dispose();
            _probe.Dispose();
            _drawer.Dispose();
            _model.Dispose();
            _services.Dispose();
            _content.Dispose();
        }
    }
}
