using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the opened model's shapes in the chosen <see cref="RenderMode"/>, with the selected shape in the wireframe colour (the other modes mark it with the outline pass).</summary>
/// <remarks>
/// <see cref="Load"/> uploads every shape of every model of a document as one interleaved vertex buffer (position, normal, uv) and one index buffer, uploads the document's decoded textures, and
/// drops what was uploaded before. Clay and textured shading use a headlight with a sky-and-ground ambient term, so the form reads from any side without a light rig; faces are drawn from both
/// sides since the importer does not know a file's winding. Textured draws each material's picked albedo texture and falls back to clay colour for a material without one. Wireframe draws the
/// edges of every triangle in one colour, with nothing hidden behind a face.
/// </remarks>
public sealed unsafe class ModelPass : IDisposable
{
    private const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        layout(location = 2) in vec2 uv;
        uniform mat4 viewProjection;
        out vec3 worldNormal;
        out vec3 worldPosition;
        out vec2 texCoord;
        void main()
        {
            worldNormal = normal;
            worldPosition = position;
            texCoord = uv;
            gl_Position = viewProjection * vec4(position, 1.0);
        }
        """;

    private const string Fragment = """
        #version 430 core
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
            vec3 baseColor = vec3(0.70, 0.69, 0.67);
            if (mode == 1 && hasTexture > 0.5)
            {
                vec4 sampled = texture(albedo, texCoord);
                baseColor = sampled.rgb;
                // The material's alpha test: the function numbers are never, less, equal, lequal, greater, notequal, gequal, always (0 is no test).
                float a = sampled.a, r = alphaReference;
                bool pass = alphaFunction == 0 || (alphaFunction == 1 && false) || (alphaFunction == 2 && a < r) || (alphaFunction == 3 && abs(a - r) < 0.002)
                    || (alphaFunction == 4 && a <= r) || (alphaFunction == 5 && a > r) || (alphaFunction == 6 && abs(a - r) >= 0.002) || (alphaFunction == 7 && a >= r) || alphaFunction == 8;
                if (!pass) discard;
            }
            vec3 lit = baseColor * (ambient + headlight * 0.62);
            color = vec4(mix(lit, tint * (0.35 + headlight * 0.75), tintAmount), 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly List<Piece> _pieces = [];
    private readonly List<uint> _textures = [];
    private readonly Dictionary<string, uint> _byName = [];
    private uint _vao, _vbo, _ebo;

    public ModelPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "model", Vertex, Fragment);
    }

    private readonly record struct Piece(int Model, int Shape, int Material, int FirstIndex, int IndexCount, uint Texture, int AlphaFunction, float AlphaReference);

    public void Load(ModelDocument? document)
    {
        Release();
        _pieces.Clear();
        if (document is null) return;
        Dictionary<string, uint> textures = UploadTextures(document);
        foreach (var (name, handle) in textures) _byName[name] = handle;
        var vertices = new List<float>();
        var indices = new List<uint>();
        for (int m = 0; m < document.Models.Count; m++)
            for (int s = 0; s < document.Models[m].Shapes.Count; s++)
            {
                ShapeData shape = document.Models[m].Shapes[s];
                if (shape.Indices.Length == 0) continue;
                uint baseVertex = (uint)(vertices.Count / 8);
                for (int v = 0; v < shape.VertexCount; v++)
                {
                    vertices.AddRange(shape.Positions.AsSpan(v * 3, 3).ToArray());
                    vertices.AddRange(shape.Normals.AsSpan(v * 3, 3).ToArray());
                    vertices.AddRange([shape.Uvs[v * 2], shape.Uvs[v * 2 + 1]]);
                }

                AlphaClip? clip = shape.MaterialIndex >= 0 && shape.MaterialIndex < document.Models[m].Materials.Count ? document.Models[m].Materials[shape.MaterialIndex].AlphaClip : null;
                _pieces.Add(new Piece(m, s, shape.MaterialIndex, indices.Count, shape.Indices.Length, AlbedoOf(document.Models[m], shape, textures), AlphaFunctionNumber(clip), clip?.Reference ?? 0f));
                indices.AddRange(shape.Indices.Select(i => i + baseVertex));
            }

        if (_pieces.Count == 0) return;
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _ebo = _gl.GenBuffer();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, [.. vertices], BufferUsageARB.StaticDraw);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        _gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, [.. indices], BufferUsageARB.StaticDraw);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)0);
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)(3 * sizeof(float)));
        _gl.EnableVertexAttribArray(2);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)(6 * sizeof(float)));
        _gl.BindVertexArray(0);
    }

    /// <param name="materialTint">Gives a colour to draw the shapes of a material in (lit like clay), or null for the mode's own look; the import window uses it to show which material each object was given.</param>
    public void Draw(in Matrix4x4 viewProjection, Vector3 eye, RenderMode mode, IReadOnlySet<ShapeSelection> selected, IReadOnlySet<MaterialSelection> hidden, Vector3 selectionColor, Func<int, Vector3?>? materialTint = null, IReadOnlySet<ShapeSelection>? hiddenShapes = null)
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
        _gl.BindVertexArray(_vao);
        foreach (Piece piece in _pieces)
        {
            if (hidden.Contains(new MaterialSelection(piece.Model, piece.Material))) continue;
            if (hiddenShapes is not null && hiddenShapes.Contains(new ShapeSelection(piece.Model, piece.Shape))) continue;
            bool isSelected = selected.Contains(new ShapeSelection(piece.Model, piece.Shape));
            Vector3? tint = mode == RenderMode.Wireframe ? null : materialTint?.Invoke(piece.Material);
            _program.Set("tint", tint ?? selectionColor);
            _program.Set("tintAmount", tint is not null ? 0.85f : isSelected && mode == RenderMode.Wireframe ? 1f : 0f);
            _program.Set("hasTexture", tint is null && mode == RenderMode.Textured && piece.Texture != 0 ? 1f : 0f);
            _program.Set("alphaFunction", piece.AlphaFunction);
            _program.Set("alphaReference", piece.AlphaReference);
            if (piece.Texture != 0) _gl.BindTexture(TextureTarget.Texture2D, piece.Texture);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)piece.IndexCount, DrawElementsType.UnsignedInt, (void*)(piece.FirstIndex * sizeof(uint)));
        }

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
        _gl.BindVertexArray(_vao);
        foreach (Piece piece in _pieces)
            if (selected.Contains(new ShapeSelection(piece.Model, piece.Shape)) && !hidden.Contains(new MaterialSelection(piece.Model, piece.Material)) && hiddenShapes?.Contains(new ShapeSelection(piece.Model, piece.Shape)) != true)
                _gl.DrawElements(PrimitiveType.Triangles, (uint)piece.IndexCount, DrawElementsType.UnsignedInt, (void*)(piece.FirstIndex * sizeof(uint)));
        _gl.BindVertexArray(0);
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>The GL texture of the decoded image with this name, with its channel sources applied, or 0 when the file's texture could not be decoded.</summary>
    public uint TextureHandle(string name) => _byName.GetValueOrDefault(name);

    public void Dispose()
    {
        Release();
        _program.Dispose();
    }

    // 0 for a material with no alpha test; otherwise 1 to 8 for never, less, equal, lequal, greater, notequal, gequal, always.
    private static int AlphaFunctionNumber(AlphaClip? clip) => clip is null ? 0 : clip.Function switch
    {
        "never" => 1, "less" => 2, "equal" => 3, "lequal" => 4, "greater" => 5, "notequal" => 6, "gequal" => 7, "always" => 8, _ => 7,
    };

    private static uint AlbedoOf(ModelData model, ShapeData shape, Dictionary<string, uint> textures)
    {
        if (shape.MaterialIndex < 0 || shape.MaterialIndex >= model.Materials.Count) return 0;
        string? name = AlbedoPicker.Pick(model.Materials[shape.MaterialIndex]);
        return name is not null && textures.TryGetValue(name, out uint handle) ? handle : 0;
    }

    private Dictionary<string, uint> UploadTextures(ModelDocument document)
    {
        Dictionary<string, uint> handles = [];
        foreach (TextureImage image in document.Images ?? [])
        {
            uint texture = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            for (int level = 0; level < image.Levels.Count; level++)
            {
                uint width = (uint)Math.Max(1, image.Width >> level), height = (uint)Math.Max(1, image.Height >> level);
                byte[] bytes = image.Levels[level];
                fixed (byte* data = bytes)
                {
                    if (image.Encoding is PixelEncoding.Rgba8 or PixelEncoding.Rgba8Srgb) _gl.TexImage2D(TextureTarget.Texture2D, level, InternalFormat.Rgba8, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
                    else _gl.CompressedTexImage2D(TextureTarget.Texture2D, level, Compressed(image.Encoding), width, height, 0, (uint)bytes.Length, data);
                }
            }

            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, image.Levels.Count - 1);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(image.Levels.Count > 1 ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear));
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleR, Source(image.Channels, 0));
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleG, Source(image.Channels, 1));
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleB, Source(image.Channels, 2));
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleA, Source(image.Channels, 3));
            _textures.Add(texture);
            handles[image.Name] = texture;
        }

        _gl.BindTexture(TextureTarget.Texture2D, 0);
        return handles;
    }

    // The stored value is always shown as it is, so the sRGB variants upload as plain unorm: the view has no gamma stage to undo the conversion.
    private static InternalFormat Compressed(PixelEncoding encoding) => encoding switch
    {
        PixelEncoding.Bc1 or PixelEncoding.Bc1Srgb => (InternalFormat)0x83F1,
        PixelEncoding.Bc2 or PixelEncoding.Bc2Srgb => (InternalFormat)0x83F2,
        PixelEncoding.Bc3 or PixelEncoding.Bc3Srgb => (InternalFormat)0x83F3,
        PixelEncoding.Bc4 => (InternalFormat)0x8DBB,
        PixelEncoding.Bc4Snorm => (InternalFormat)0x8DBC,
        PixelEncoding.Bc5 => (InternalFormat)0x8DBD,
        PixelEncoding.Bc5Snorm => (InternalFormat)0x8DBE,
        _ => (InternalFormat)0x8E8C,
    };

    // BNTX numbers a channel's source zero 0, one 1, red 2, green 3, blue 4, alpha 5; GL's swizzle takes the matching enum.
    private static int Source(uint channels, int channel) => (int)((channels >> (8 * channel)) & 0xFF) switch
    {
        0 => 0,
        1 => 1,
        3 => (int)GLEnum.Green,
        4 => (int)GLEnum.Blue,
        5 => (int)GLEnum.Alpha,
        _ => (int)GLEnum.Red,
    };

    private void Release()
    {
        foreach (uint texture in _textures) _gl.DeleteTexture(texture);
        _textures.Clear();
        _byName.Clear();
        if (_vao == 0) return;
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _vao = _vbo = _ebo = 0;
    }
}
