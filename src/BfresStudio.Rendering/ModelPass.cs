using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the opened model's shapes in the chosen <see cref="RenderMode"/>, with the selected shape in the wireframe colour (the other modes mark it with the outline pass).</summary>
/// <remarks>
/// <see cref="Load(ModelDocument?)"/> uploads every shape of every model of a document as one <see cref="ModelMesh"/>, puts the document's decoded textures on
/// the card as a <see cref="TextureSet"/> (or takes one that is already there), and drops what was uploaded before. Clay and textured shading use a headlight with a sky-and-ground ambient term, so the form reads from any side without a light rig; faces are drawn from both
/// sides since the importer does not know a file's winding. Textured draws each material's picked albedo texture and falls back to clay colour for a material without one. Wireframe draws the
/// edges of every triangle in one colour, with nothing hidden behind a face.
/// In the textured mode a material of a game that has a shader of its own is drawn by <see cref="GameShading"/> instead, and one that shader finds see-through is drawn after all the others, over them.
/// </remarks>
public sealed unsafe class ModelPass : IDisposable
{
    internal const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        layout(location = 2) in vec2 uv;
        layout(location = 3) in vec2 uv1;
        uniform mat4 viewProjection;
        out vec3 worldNormal;
        out vec3 worldPosition;
        out vec2 texCoord;
        out vec2 secondCoord;
        void main()
        {
            worldNormal = normal;
            worldPosition = position;
            texCoord = uv;
            secondCoord = uv1;
            gl_Position = viewProjection * vec4(position, 1.0);
        }
        """;

    private const string Fragment = """
        in vec3 worldNormal;
        in vec3 worldPosition;
        in vec2 texCoord;
        uniform vec3 eye;
        uniform vec3 tint;
        uniform float tintAmount;
        uniform int mode;
        uniform float hasTexture;
        uniform int alphaFunction;
        uniform float alphaReference;
        uniform sampler2D albedo;
        out vec4 color;
        void main()
        {
            if (mode == 3)
            {
                color = vec4(1.0);
                return;
            }

            if (mode == 2)
            {
                color = vec4(mix(vec3(0.80), tint, tintAmount), 1.0);
                return;
            }

            vec3 n = normalize(worldNormal);
            vec3 toEye = normalize(eye - worldPosition);
            if (dot(n, toEye) < 0.0) n = -n;
            float headlight = max(dot(n, toEye), 0.0);
            float sky = n.y * 0.5 + 0.5;
            vec3 ambient = mix(vec3(0.16, 0.15, 0.15), vec3(0.34, 0.35, 0.37), sky);
            vec3 baseColor = clayColor;
            if (mode == 1 && hasTexture > 0.5)
            {
                vec4 sampled = texture(albedo, texCoord);
                baseColor = sampled.rgb;
                if (!alphaPass(sampled.a, alphaFunction, alphaReference)) discard;
            }
            vec3 lit = baseColor * (ambient + headlight * 0.62);
            color = vec4(mix(lit, tint * (0.35 + headlight * 0.75), tintAmount), 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly List<Piece> _pieces = [];
    private readonly GameShading _shading;
    private TextureSet? _textures;
    private ModelMesh? _mesh;
    private TextureGame? _detected;

    public ModelPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "model", Vertex, ShaderSource.Fragment(Fragment));
        _shading = new GameShading(gl);
    }

    private readonly record struct Piece(int Model, int Shape, int Material, MaterialData? Data, int FirstIndex, int IndexCount, uint Texture, int AlphaFunction, float AlphaReference);

    public void Load(ModelDocument? document) => Load(document, null);

    // A set handed in is this document's and becomes the pass's; whatever of it is not on the card yet goes up now.
    internal void Load(ModelDocument? document, TextureSet? textures)
    {
        Release();
        _pieces.Clear();
        if (document is null) return;
        _textures = textures ?? new TextureSet(_gl, document);
        _textures.Upload(TimeSpan.MaxValue);
        _detected = GameProfiles.Detect(document);
        (int Model, int Index, ShapeData Data)[] shapes = [.. document.Models.SelectMany((model, m) => model.Shapes.Select((shape, s) => (m, s, shape))).Where(s => s.shape.Indices.Length > 0)];
        if (shapes.Length == 0) return;
        _mesh = new ModelMesh(_gl, [.. shapes.Select(s => s.Data)]);
        int index = 0;
        foreach (var (m, s, shape) in shapes)
        {
            ModelData model = document.Models[m];
            MaterialData? material = shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count ? model.Materials[shape.MaterialIndex] : null;
            uint albedo = material is not null && AlbedoPicker.Pick(material) is { } name ? TextureHandle(name) : 0;
            _pieces.Add(new Piece(m, s, shape.MaterialIndex, material, index, shape.Indices.Length, albedo, AlphaFunctionNumber(material?.AlphaClip), material?.AlphaClip?.Reference ?? 0f));
            index += shape.Indices.Length;
        }
    }

    // materialTint gives a colour to draw the shapes of a material in (lit like clay), or null for the mode's own look. A game given here is followed instead of the one the document was detected as.
    public void Draw(in Matrix4x4 viewProjection, Vector3 eye, RenderMode mode, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, Vector3 selectionColor, Func<int, Vector3?>? materialTint = null, IReadOnlySet<ShapeSelection>? hiddenShapes = null, TextureGame? game = null)
    {
        if (_pieces.Count == 0) return;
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
        _gl.ActiveTexture(TextureUnit.Texture0);
        _mesh!.Bind();
        List<(Piece Piece, MaterialBlend Blend)> over = [];
        foreach (Piece piece in _pieces)
        {
            if (hidden.Contains(new MaterialSelection(piece.Model, piece.Material))) continue;
            if (hiddenShapes is not null && hiddenShapes.Contains(new ShapeSelection(piece.Model, piece.Shape))) continue;
            bool isSelected = selected.Contains(new ShapeSelection(piece.Model, piece.Shape));
            Vector3? tint = mode == RenderMode.Wireframe ? null : materialTint?.Invoke(piece.Material);
            if (mode == RenderMode.Textured && tint is null && piece.Data is { } data)
            {
                MaterialBlend blend = _shading.BlendOf(game ?? _detected, data, _textures!);
                if (blend != MaterialBlend.Opaque)
                {
                    over.Add((piece, blend));
                    continue;
                }

                if (_shading.Use(game ?? _detected, data, _textures!, viewProjection, eye, piece.AlphaFunction, piece.AlphaReference))
                {
                    DrawPiece(piece);
                    continue;
                }
            }

            _program.Use();
            _program.Set("tint", tint ?? selectionColor);
            _program.Set("tintAmount", tint is not null ? 0.85f : isSelected && mode == RenderMode.Wireframe ? 1f : 0f);
            _program.Set("hasTexture", tint is null && mode == RenderMode.Textured && piece.Texture != 0 ? 1f : 0f);
            _program.Set("alphaFunction", piece.AlphaFunction);
            _program.Set("alphaReference", piece.AlphaReference);
            if (piece.Texture != 0) _gl.BindTexture(TextureTarget.Texture2D, piece.Texture);
            DrawPiece(piece);
        }

        DrawOver(over, game ?? _detected, viewProjection, eye);
        _gl.BindVertexArray(0);
        _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
    }

    /// <summary>Draws just the selected shape as solid white, for the outline's mask; no lighting, no depth.</summary>
    public void DrawMask(in Matrix4x4 viewProjection, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, IReadOnlySet<ShapeSelection>? hiddenShapes = null)
    {
        if (_pieces.Count == 0) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("mode", 3);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);
        _mesh!.Bind();
        foreach (Piece piece in _pieces)
            if (selected.Contains(new ShapeSelection(piece.Model, piece.Shape)) && !hidden.Contains(new MaterialSelection(piece.Model, piece.Material)) && hiddenShapes?.Contains(new ShapeSelection(piece.Model, piece.Shape)) != true)
                DrawPiece(piece);
        _gl.BindVertexArray(0);
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>The GL texture of the decoded image with this name, with its channel sources applied, or 0 when the file's texture could not be decoded.</summary>
    public uint TextureHandle(string name) => _textures?.Handle(name) ?? 0;

    public void Dispose()
    {
        Release();
        _shading.Dispose();
        _program.Dispose();
    }

    // See-through pieces hide nothing that is drawn after them, and leave the view's own alpha as it was.
    private void DrawOver(IReadOnlyList<(Piece Piece, MaterialBlend Blend)> pieces, TextureGame? game, in Matrix4x4 viewProjection, Vector3 eye)
    {
        if (pieces.Count == 0) return;
        _gl.Enable(EnableCap.Blend);
        _gl.DepthMask(false);
        foreach (var (piece, blend) in pieces)
        {
            BlendingFactor behind = blend == MaterialBlend.Additive ? BlendingFactor.One : BlendingFactor.OneMinusSrcAlpha;
            _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, behind, BlendingFactor.Zero, BlendingFactor.One);
            if (_shading.Use(game, piece.Data!, _textures!, viewProjection, eye, piece.AlphaFunction, piece.AlphaReference)) DrawPiece(piece);
        }

        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }

    private void DrawPiece(in Piece piece) => _gl.DrawElements(PrimitiveType.Triangles, (uint)piece.IndexCount, DrawElementsType.UnsignedInt, (void*)(piece.FirstIndex * sizeof(uint)));

    // 0 for a material with no alpha test; otherwise 1 to 8 for never, less, equal, lequal, greater, notequal, gequal, always.
    private static int AlphaFunctionNumber(AlphaClip? clip) => clip is null ? 0 : clip.Function switch
    {
        "never" => 1, "less" => 2, "equal" => 3, "lequal" => 4, "greater" => 5, "notequal" => 6, "gequal" => 7, "always" => 8, _ => 7,
    };

    private void Release()
    {
        _textures?.Dispose();
        _textures = null;
        _mesh?.Dispose();
        _mesh = null;
        _shading.Forget();
    }
}
