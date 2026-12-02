using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the viewport's scene into an image of the requested size and returns the texture the UI shows.</summary>
/// <remarks>
/// Background gradient, model, then floor grid; in Shaded mode the game renderer's picture goes over the grid instead. GL thread only, and the default framebuffer is bound again after
/// <see cref="Render"/>. <see cref="Prepare"/> uploads the next document a slice per frame.
/// </remarks>
public sealed class ViewportRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ViewportTarget _target;
    private readonly BackgroundPass _background;
    private readonly GridPass _grid;
    private readonly ModelPass _model;
    private readonly ShadedImagePass _shadedImage;
    private readonly SkeletonPass _skeleton;
    private readonly OutlinePass _outline;
    private static readonly Vector3 SelectionColor = new(0.28f, 0.45f, 0.70f), Orange = new(1f, 0.62f, 0.12f);

    public ViewportRenderer(GL gl)
    {
        _gl = gl;
        _target = new ViewportTarget(gl);
        _background = new BackgroundPass(gl);
        _grid = new GridPass(gl);
        _model = new ModelPass(gl);
        _shadedImage = new ShadedImagePass(gl);
        _skeleton = new SkeletonPass(gl);
        _outline = new OutlinePass(gl);
        Images = new FrameImage(gl);
        Logo = new AppLogo(gl);
    }

    public FrameImage Images { get; }

    public AppLogo Logo { get; }

    // 0 when it has none.
    public uint TextureHandle(string name) => _model.TextureHandle(name);

    // The caller disposes it.
    public PreviewPanel NewPreviewPanel() => new(_gl);

    private static readonly TimeSpan UploadSlice = TimeSpan.FromMilliseconds(8);

    private TextureSet? _coming;
    private ModelDocument? _document;
    private IReadOnlySet<BoneSelection>? _hiddenBones;
    private PosedFrame? _pose;

    // True once all are uploaded.
    public bool Prepare(ModelDocument next)
    {
        if (!ReferenceEquals(_coming?.Document, next))
        {
            DropPrepared();
            _coming = new TextureSet(_gl, next);
        }

        return _coming.Upload(UploadSlice);
    }

    public void DropPrepared()
    {
        _coming?.Dispose();
        _coming = null;
    }

    public void SetDocument(ModelDocument? document, IReadOnlySet<BoneSelection>? hiddenBones = null)
    {
        if (!ReferenceEquals(_coming?.Document, document)) DropPrepared();
        _model.Load(document, _coming);
        _coming = null;
        Rest(document, hiddenBones);
    }

    public void Edited(ModelDocument? document, bool geometryChanged, IReadOnlySet<BoneSelection>? hiddenBones = null)
    {
        if (geometryChanged) _model.Load(document);
        Rest(document, hiddenBones);
    }

    public void Pose(PosedFrame? frame)
    {
        if (ReferenceEquals(frame, _pose)) return;
        bool bones = Moves(frame) || Moves(_pose);
        _pose = frame;
        _model.Pose(frame);
        if (bones) _skeleton.Load(Moves(frame) && _document is not null ? PosedDocument.Bones(_document, frame!) : _document, _hiddenBones);
    }

    private static bool Moves(PosedFrame? frame) => frame?.Models.Any(m => m is not null) == true;

    private void Rest(ModelDocument? document, IReadOnlySet<BoneSelection>? hiddenBones)
    {
        (_document, _hiddenBones, _pose) = (document, hiddenBones, null);
        _model.Pose(null);
        _skeleton.Load(document, hiddenBones);
    }

    public uint Render(OrbitCamera camera, ViewportSettings settings, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, BoneSelection? selectedBone, IShadedProvider? shaded, int width, int height, IReadOnlySet<ShapeSelection>? hiddenShapes = null, TextureGame? game = null)
    {
        // The game renderer draws first and restores the GL state it changes.
        ShadedFrame? frame = settings.Mode == RenderMode.Shaded ? shaded?.Render(camera, Math.Max(width, 1), Math.Max(height, 1)) : null;
        // A shaded picture lags the camera, so the rest is drawn from its view.
        OrbitCamera seen = frame?.Camera ?? camera;
        Matrix4x4 viewProjection = seen.View * seen.Projection(frame is null ? Math.Max(width, 1) / (float)Math.Max(height, 1) : frame.Width / (float)frame.Height);
        if (_pose is not null) (hidden, hiddenShapes) = (_pose.HiddenMaterials(hidden), _pose.HiddenShapes(hiddenShapes));
        bool outlined = selected.Count > 0 && settings.Mode != RenderMode.Wireframe;
        if (outlined)
        {
            _outline.BeginMask(Math.Max(width, 1), Math.Max(height, 1));
            _model.DrawMask(viewProjection, selected, hidden, hiddenShapes);
        }

        _target.Begin(width, height);
        _gl.ClearDepth(1.0);
        _gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.ColorBufferBit);
        _background.Draw(settings.Background);
        if (frame is null) _model.Draw(viewProjection, camera.Eye, settings.Mode == RenderMode.Shaded ? RenderMode.Clay : settings.Mode, selected, hidden, SelectionColor, null, hiddenShapes, game);
        _grid.Draw(seen, viewProjection, settings);
        if (frame is not null) _shadedImage.Draw(frame);
        if (outlined) _outline.Draw(Orange);
        _skeleton.Draw(viewProjection, settings, selectedBone);
        _target.Resolve();
        return _target.Texture;
    }

    public void Dispose()
    {
        Logo.Dispose();
        Images.Dispose();
        _outline.Dispose();
        _skeleton.Dispose();
        _shadedImage.Dispose();
        DropPrepared();
        _model.Dispose();
        _grid.Dispose();
        _background.Dispose();
        _target.Dispose();
    }
}
