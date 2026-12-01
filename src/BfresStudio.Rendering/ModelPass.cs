using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the opened model's shapes in the chosen <see cref="RenderMode"/>, with the selected shape in the wireframe colour (the other modes mark it with the outline pass).</summary>
/// <remarks>
/// <see cref="Load(ModelDocument?)"/> uploads a document as <see cref="ModelPieces"/>. Clay and textured use a headlight with sky and ground ambient, drawing both sides since file winding is unknown;
/// wireframe draws all edges with nothing hidden. In textured mode, games with a shader of their own go through <see cref="GameShading"/>, see-through materials last, and a sun adds
/// <see cref="SunPasses"/> and a twice-fine <see cref="FinePass"/>.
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
        layout(location = 7) in vec4 laterUvs;
        layout(std430, binding = 0) readonly buffer Palette { mat4 palette[]; };
        uniform mat4 viewProjection;
        out vec3 worldNormal;
        out vec3 worldPosition;
        out vec2 texCoord;
        out vec2 secondCoord;
        out vec3 worldTangent;
        out vec2 thirdCoord;
        out vec2 fourthCoord;
        void main()
        {
            mat4 skin = palette[bones.x] * weights.x + palette[bones.y] * weights.y + palette[bones.z] * weights.z + palette[bones.w] * weights.w;
            vec4 placed = skin * vec4(position, 1.0);
            worldNormal = mat3(skin) * normal;
            worldPosition = placed.xyz;
            texCoord = uv;
            secondCoord = uv1;
            thirdCoord = laterUvs.xy;
            fourthCoord = laterUvs.zw;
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
        _program = new ShaderProgram(gl, "model", Vertex, ShaderSource.OnModel("Model.frag"));
        _shading = new GameShading(gl);
        _sun = new SunPasses(gl);
        _fine = new FinePass(gl);
    }

    public void Load(ModelDocument? document) => Load(document, null);

    // The pass takes ownership of a given texture set.
    internal void Load(ModelDocument? document, TextureSet? textures)
    {
        Release();
        if (document is not null) _model = new ModelPieces(_gl, document, textures);
    }

    public void Pose(PosedFrame? frame) => _model?.Pose(frame, _shading.Forget);

    // materialTint colours a material's shapes, lit like clay. A given game overrides the detected one.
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
            piece.BindOpenings(_gl, _program);
            if (piece.Albedo.Texture != 0) _gl.BindTexture(TextureTarget.Texture2D, piece.Albedo.Texture);
            piece.Draw(_gl);
        }

        DrawOver(over, followed, textures, viewProjection, eye, sun);
        if (sun is not null) _fine.Lay();
        _gl.BindVertexArray(0);
        _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
    }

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

    public uint TextureHandle(string name) => _model?.Textures.Handle(name) ?? 0;

    public void Dispose()
    {
        Release();
        _shading.Dispose();
        _sun.Dispose();
        _fine.Dispose();
        _program.Dispose();
    }

    // See-through pieces hide nothing drawn after them.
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
