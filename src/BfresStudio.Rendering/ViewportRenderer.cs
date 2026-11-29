using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the viewport's scene into an image of the requested size and returns the texture the UI shows.</summary>
/// <remarks>
/// A frame is the background gradient, the model, then the floor grid, so the floor is hidden by the model where it should be. In the Shaded mode the model is the game renderer's picture, drawn last over the grid. It owns its target and passes and is used from the GL thread only. After <see cref="Render"/> the default
/// framebuffer is bound again, so the UI's own drawing continues unaffected. A document that is about to be shown can be sent ahead with <see cref="Prepare"/>, a slice of a frame at a time, while the one
/// on screen is still drawn.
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

    /// <summary>The texture of the material preview shown in the inspector.</summary>
    public FrameImage Images { get; }

    /// <summary>The application icon, drawn in the title bar.</summary>
    public AppLogo Logo { get; }

    /// <summary>The GL texture of a decoded texture of the opened file, for the Textures tab, or 0 when it has none.</summary>
    public uint TextureHandle(string name) => _model.TextureHandle(name);

    /// <summary>A scene of its own for a window that shows some other model than the opened one; the caller disposes it.</summary>
    public PreviewPanel NewPreviewPanel() => new(_gl);

    // How long a frame spends putting a coming document's textures on the card, which leaves the rest of it for drawing.
    private static readonly TimeSpan UploadSlice = TimeSpan.FromMilliseconds(8);

    private TextureSet? _coming;
    private ModelDocument? _document;
    private IReadOnlySet<BoneSelection>? _hiddenBones;
    private PosedFrame? _pose;

    // Puts more of the textures of a document that is not shown yet on the card, and returns true once all of them are there.
    public bool Prepare(ModelDocument next)
    {
        if (!ReferenceEquals(_coming?.Document, next))
        {
            DropPrepared();
            _coming = new TextureSet(_gl, next);
        }

        return _coming.Upload(UploadSlice);
    }

    // Lets go of what was prepared for a document that will not be shown.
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

    /// <summary>Takes in an edited document: the skeleton is always drawn again, the geometry only when shapes or materials changed.</summary>
    public void Edited(ModelDocument? document, bool geometryChanged, IReadOnlySet<BoneSelection>? hiddenBones = null)
    {
        if (geometryChanged) _model.Load(document);
        Rest(document, hiddenBones);
    }

    /// <summary>Draws the model and its bones in this pose from now on, or as the file has them for null.</summary>
    public void Pose(PosedFrame? frame)
    {
        if (ReferenceEquals(frame, _pose)) return;
        // The bones are drawn again only where a pose moves them, or one before it did.
        bool bones = Moves(frame) || Moves(_pose);
        _pose = frame;
        _model.Pose(frame);
        if (bones) _skeleton.Load(Moves(frame) && _document is not null ? PosedDocument.Bones(_document, frame!) : _document, _hiddenBones);
    }

    private static bool Moves(PosedFrame? frame) => frame?.Models.Any(m => m is not null) == true;

    // A document taken in is drawn as its file has it until a pose is given again.
    private void Rest(ModelDocument? document, IReadOnlySet<BoneSelection>? hiddenBones)
    {
        (_document, _hiddenBones, _pose) = (document, hiddenBones, null);
        _model.Pose(null);
        _skeleton.Load(document, hiddenBones);
    }

    public uint Render(OrbitCamera camera, ViewportSettings settings, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, BoneSelection? selectedBone, IShadedProvider? shaded, int width, int height, IReadOnlySet<ShapeSelection>? hiddenShapes = null, TextureGame? game = null)
    {
        // The game renderer draws first, in targets of its own, and resets the GL state it changed before the studio's passes run.
        ShadedFrame? frame = settings.Mode == RenderMode.Shaded ? shaded?.Render(camera, Math.Max(width, 1), Math.Max(height, 1)) : null;
        // A shaded picture trails a moving view, so everything else is drawn from where it was taken and stays on the model.
        OrbitCamera seen = frame?.Camera ?? camera;
        Matrix4x4 viewProjection = seen.View * seen.Projection(frame is null ? Math.Max(width, 1) / (float)Math.Max(height, 1) : frame.Width / (float)frame.Height);
        // What the pose puts out of sight, or brings into it.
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
        _background.Draw();
        // Until the shaded picture exists the model shows as clay, so the view is never empty.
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
