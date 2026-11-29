using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the opened model's shapes in the chosen <see cref="RenderMode"/>, with the selected shape in the wireframe colour (the other modes mark it with the outline pass).</summary>
/// <remarks>
/// <see cref="Load(ModelDocument?)"/> puts a document on the card as <see cref="ModelPieces"/> (taking a <see cref="TextureSet"/> that is already there) and drops what was uploaded before.
/// Clay and textured shading use a headlight with a sky-and-ground ambient term, so the form reads from any side without a light rig; faces are drawn from both
/// sides since the importer does not know a file's winding. Textured draws each material's picked albedo texture and falls back to clay colour for a material without one. Wireframe draws the
/// edges of every triangle in one colour, with nothing hidden behind a face.
/// In the textured mode a material of a game that has a shader of its own is drawn by <see cref="GameShading"/> instead, and one that shader finds see-through is drawn after all the others, over them.
/// Where that shader has a sun, <see cref="SunPasses"/> first draws its view of what is solid and shown, and the model is drawn twice as fine through <see cref="FinePass"/>.
/// </remarks>
public sealed class ModelPass : IDisposable
{
    internal const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        layout(location = 2) in vec2 uv;
        layout(location = 3) in vec2 uv1;
        layout(location = 4) in vec3 tangent;
        layout(location = 5) in uvec4 bones;
        layout(location = 6) in vec4 weights;
        layout(std430, binding = 0) readonly buffer Palette { mat4 palette[]; };
        uniform mat4 viewProjection;
        out vec3 worldNormal;
        out vec3 worldPosition;
        out vec2 texCoord;
        out vec2 secondCoord;
        out vec3 worldTangent;
        void main()
        {
            mat4 skin = palette[bones.x] * weights.x + palette[bones.y] * weights.y + palette[bones.z] * weights.z + palette[bones.w] * weights.w;
            vec4 placed = skin * vec4(position, 1.0);
            worldNormal = mat3(skin) * normal;
            worldPosition = placed.xyz;
            texCoord = uv;
            secondCoord = uv1;
            worldTangent = mat3(skin) * tangent;
            gl_Position = viewProjection * placed;
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly GameShading _shading;
    private readonly SunPasses _sun;
    private readonly FinePass _fine;
    private ModelPieces? _model;

    public ModelPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "model", Vertex, ShaderSource.Fragment(ShaderSource.Read("Model.frag")));
        _shading = new GameShading(gl);
        _sun = new SunPasses(gl);
        _fine = new FinePass(gl);
    }

    public void Load(ModelDocument? document) => Load(document, null);

    // A set handed in is this document's and becomes the pass's; whatever of it is not on the card yet goes up now.
    internal void Load(ModelDocument? document, TextureSet? textures)
    {
        Release();
        if (document is not null) _model = new ModelPieces(_gl, document, textures);
    }

    /// <summary>Draws the loaded document in this pose from now on, or as the file has it for null.</summary>
    public void Pose(PosedFrame? frame) => _model?.Pose(frame, _shading.Forget);

    // materialTint gives a colour to draw the shapes of a material in (lit like clay), or null for the mode's own look. A game given here is followed instead of the one the document was detected as.
    public void Draw(in Matrix4x4 viewProjection, Vector3 eye, RenderMode mode, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, Vector3 selectionColor, Func<int, Vector3?>? materialTint = null, IReadOnlySet<ShapeSelection>? hiddenShapes = null, TextureGame? game = null)
    {
        if (_model is not { Mesh: { } mesh, Palette: { } palette, Textures: var textures }) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("eye", eye);
        _program.Set("tint", selectionColor);
        _program.Set("mode", mode == RenderMode.Wireframe ? 2 : mode == RenderMode.Textured ? 1 : 0);
        _program.Set("albedo", 0);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.CullFace);
        if (mode == RenderMode.Wireframe) _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
        mesh.Bind();
        palette.Bind();
        TextureGame? followed = game ?? _model.Game;
        ModelPiece[] shown = [.. _model.All.Where(p => IsShown(p, hidden, hiddenShapes))];
        SunView? sun = mode == RenderMode.Textured ? LightFrom(shown, followed, materialTint, viewProjection, eye) : null;
        // The sun's passes draw with vertices and a program of their own.
        mesh.Bind();
        _program.Use();
        _gl.ActiveTexture(TextureUnit.Texture0);
        List<(ModelPiece Piece, MaterialBlend Blend)> over = [];
        foreach (ModelPiece piece in shown)
        {
            bool isSelected = selected.Contains(new ShapeSelection(piece.Model, piece.Shape));
            Vector3? tint = mode == RenderMode.Wireframe ? null : materialTint?.Invoke(piece.Material);
            if (mode == RenderMode.Textured && tint is null && piece.Data is { } data)
            {
                MaterialBlend blend = _shading.BindingOf(followed, data, textures)?.Blend ?? MaterialBlend.Opaque;
                if (blend != MaterialBlend.Opaque)
                {
                    over.Add((piece, blend));
                    continue;
                }

                if (_shading.Use(followed, piece, textures, viewProjection, eye, sun))
                {
                    piece.Draw(_gl);
                    continue;
                }
            }

            _program.Use();
            _program.Set("tint", tint ?? selectionColor);
            _program.Set("tintAmount", tint is not null ? 0.85f : isSelected && mode == RenderMode.Wireframe ? 1f : 0f);
            _program.Set("hasTexture", tint is null && mode == RenderMode.Textured && piece.Albedo.Texture != 0 ? 1f : 0f);
            _program.Set("albedoUv", piece.Albedo.Uv);
            _program.Set("albedoTransform", piece.Albedo.Transform);
            _program.Set("alphaFunction", piece.AlphaFunction);
            _program.Set("alphaReference", piece.AlphaReference);
            if (piece.Albedo.Texture != 0) _gl.BindTexture(TextureTarget.Texture2D, piece.Albedo.Texture);
            piece.Draw(_gl);
        }

        DrawOver(over, followed, textures, viewProjection, eye, sun);
        if (sun is not null) _fine.Lay();
        _gl.BindVertexArray(0);
        _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
    }

    /// <summary>Draws just the selected shape as solid white, for the outline's mask; no lighting, no depth.</summary>
    public void DrawMask(in Matrix4x4 viewProjection, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, IReadOnlySet<ShapeSelection>? hiddenShapes = null)
    {
        if (_model is not { Mesh: { } mesh, Palette: { } palette }) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("mode", 3);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);
        mesh.Bind();
        palette.Bind();
        foreach (ModelPiece piece in _model.All)
            if (selected.Contains(new ShapeSelection(piece.Model, piece.Shape)) && IsShown(piece, hidden, hiddenShapes))
                piece.Draw(_gl);
        _gl.BindVertexArray(0);
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>The GL texture of the decoded image with this name, with its channel sources applied, or 0 when the file's texture could not be decoded.</summary>
    public uint TextureHandle(string name) => _model?.Textures.Handle(name) ?? 0;

    public void Dispose()
    {
        Release();
        _shading.Dispose();
        _sun.Dispose();
        _fine.Dispose();
        _program.Dispose();
    }

    // See-through pieces hide nothing that is drawn after them, and cover the picture only as far as they cover what is behind them.
    private void DrawOver(IReadOnlyList<(ModelPiece Piece, MaterialBlend Blend)> pieces, TextureGame? game, TextureSet textures, in Matrix4x4 viewProjection, Vector3 eye, SunView? sun)
    {
        if (pieces.Count == 0) return;
        _gl.Enable(EnableCap.Blend);
        _gl.DepthMask(false);
        foreach (var (piece, blend) in pieces)
        {
            BlendingFactor behind = blend == MaterialBlend.Additive ? BlendingFactor.One : BlendingFactor.OneMinusSrcAlpha;
            BlendingFactor cover = blend == MaterialBlend.Additive ? BlendingFactor.Zero : BlendingFactor.One;
            _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, behind, cover, behind);
            if (_shading.Use(game, piece, textures, viewProjection, eye, sun)) piece.Draw(_gl);
        }

        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }

    private static bool IsShown(in ModelPiece piece, IReadOnlySet<MaterialSelection> hidden, IReadOnlySet<ShapeSelection>? hiddenShapes) =>
        !hidden.Contains(new MaterialSelection(piece.Model, piece.Material)) && hiddenShapes?.Contains(new ShapeSelection(piece.Model, piece.Shape)) != true;

    // Where one of the pieces about to be drawn is shaded by a sun: turns drawing to the fine picture, and returns the sun's view of the solid pieces in it.
    private SunView? LightFrom(IReadOnlyList<ModelPiece> pieces, TextureGame? game, Func<int, Vector3?>? materialTint, in Matrix4x4 viewProjection, Vector3 eye)
    {
        Vector3? sun = null;
        List<ShadowCaster> casters = [];
        foreach (ModelPiece piece in pieces)
        {
            if (piece.Data is not { } data || materialTint?.Invoke(piece.Material) is not null) continue;
            if (_shading.BindingOf(game, data, _model!.Textures) is not { Sun: { } toSun } binding) continue;
            sun = toSun;
            if (binding.Blend == MaterialBlend.Opaque) casters.Add(new ShadowCaster(piece, binding.Textures.FirstOrDefault(t => t.Part == "opacity")));
        }

        if (sun is not { } found) return null;
        _fine.Begin();
        return _sun.Draw(found, casters, viewProjection, eye);
    }

    private void Release()
    {
        _model?.Dispose();
        _model = null;
        _shading.Forget();
    }
}
