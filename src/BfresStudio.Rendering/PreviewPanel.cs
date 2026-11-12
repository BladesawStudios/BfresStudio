using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>A small scene of its own, for a window that shows a model other than the opened one (the import window's old and new picture): background, model, floor and bones, drawn into a target of its own.</summary>
/// <remarks>It never touches the viewport's scene. Used from the GL thread only; after <see cref="Render"/> the default framebuffer is bound again.</remarks>
public sealed class PreviewPanel : IDisposable
{
    private readonly GL _gl;
    private readonly ViewportTarget _target;
    private readonly BackgroundPass _background;
    private readonly GridPass _grid;
    private readonly ModelPass _model;
    private readonly SkeletonPass _skeleton;
    private readonly ViewportSettings _settings = new() { ShowGrid = true, ShowAxes = false, ShowSkeleton = true };
    private static readonly IReadOnlySet<ShapeSelection> NoShapes = new HashSet<ShapeSelection>();
    private static readonly IReadOnlySet<MaterialSelection> NoMaterials = new HashSet<MaterialSelection>();

    public PreviewPanel(GL gl)
    {
        _gl = gl;
        _target = new ViewportTarget(gl);
        _background = new BackgroundPass(gl);
        _grid = new GridPass(gl);
        _model = new ModelPass(gl);
        _skeleton = new SkeletonPass(gl);
    }

    /// <summary>Takes in the document to draw (or none); everything uploaded for the one before is dropped.</summary>
    public void Load(ModelDocument? document)
    {
        _model.Load(document);
        _skeleton.Load(document);
    }

    /// <param name="materialTint">A colour for the shapes of a material, or null for the mode's own look.</param>
    public uint Render(OrbitCamera camera, RenderMode mode, bool showSkeleton, Func<int, Vector3?>? materialTint, int width, int height)
    {
        width = Math.Max(width, 1);
        height = Math.Max(height, 1);
        Matrix4x4 viewProjection = camera.View * camera.Projection(width / (float)height);
        _settings.ShowSkeleton = showSkeleton;
        _target.Begin(width, height);
        _gl.ClearDepth(1.0);
        _gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.ColorBufferBit);
        _background.Draw();
        _model.Draw(viewProjection, camera.Eye, mode, NoShapes, NoMaterials, Vector3.One, materialTint);
        _grid.Draw(camera, viewProjection, _settings);
        _skeleton.Draw(viewProjection, _settings, null);
        _target.Resolve();
        return _target.Texture;
    }

    public void Dispose()
    {
        _skeleton.Dispose();
        _model.Dispose();
        _grid.Dispose();
        _background.Dispose();
        _target.Dispose();
    }
}
