using System.Numerics;

namespace BfresStudio;

/// <summary>What one opened model file holds, in the form the panels and the renderer read: the file's identity, its models, and its textures.</summary>
/// <remarks>
/// <see cref="Images"/> holds the decoded pixels of the textures the file carries and of those its materials name, for the textured view and the texture list.
/// It is plain data built by the importer; an edit makes a new document through <see cref="Editor"/>, which holds the file the document was read from. Geometry is posed in the skeleton's bind pose, in model space; an animation moves it from there by each shape's <see cref="SkinData"/>,
/// at <see cref="FramesPerSecond"/> frames a second, the rate of the file's game.
/// </remarks>
public sealed record ModelDocument(string Path, string Platform, string Version, IReadOnlyList<ModelData> Models, IReadOnlyList<TextureInfo> Textures, IReadOnlyList<TextureImage>? Images = null, IModelEditor? Editor = null, IReadOnlyList<AnimationClip>? Animations = null)
{
    public float FramesPerSecond { get; init; } = Playback.FramesPerSecond;

    public string Name => System.IO.Path.GetFileName(Path);

    // True when a texture the model file does not hold was added or replaced here, so the file alone does not show the model as it is.
    public bool HasHeldTextures => Textures.Any(t => t.Held is not null);

    public int ShapeCount => Models.Sum(m => m.Shapes.Count);

    public int MaterialCount => Models.Sum(m => m.Materials.Count);

    public int TriangleCount => Models.Sum(m => m.Shapes.Sum(s => s.Indices.Length / 3));

    /// <summary>The box around every shape of every model; a degenerate box at the origin when the file draws nothing.</summary>
    public (Vector3 Min, Vector3 Max) Bounds
    {
        get
        {
            var boxes = Models.SelectMany(m => m.Shapes).Where(s => s.Indices.Length > 0).ToList();
            if (boxes.Count == 0) return (Vector3.Zero, Vector3.Zero);
            return (boxes.Select(s => s.Min).Aggregate(Vector3.Min), boxes.Select(s => s.Max).Aggregate(Vector3.Max));
        }
    }
}

public sealed record ModelData(string Name, IReadOnlyList<ShapeData> Shapes, IReadOnlyList<MaterialData> Materials, IReadOnlyList<BoneData>? Bones = null, BoneScaling Scaling = BoneScaling.Standard)
{
    public IReadOnlyList<BoneData> Skeleton => Bones ?? [];
}

/// <summary>One bone of a model's skeleton: its place in the hierarchy (the index of its parent, or -1 for a root), its local transform and where its joint sits in model space in the bind pose.</summary>
/// <remarks><see cref="Compensate"/> is the bone's segment scale compensation, which only some of a skeleton's scaling modes heed.</remarks>
public sealed record BoneData(string Name, int Parent, Vector3 Position, BoneRotation Rotation, Vector3 Scale, Vector3 Head, bool Visible = true, bool Compensate = false)
{
    public Vector3 RotationDegrees => Rotation.Degrees;
}

/// <summary>One drawable piece: interleaved-free vertex arrays (three floats a position and a normal, two a uv) and triangle indices.</summary>
/// <remarks><see cref="Uvs1"/> is the second set of texture coordinates, and <see cref="Tangents"/> the xyz tangent vectors, both null when absent. <see cref="Bone"/> is the skeleton's bone the shape hangs from, or -1 for none. <see cref="Indices"/> are those of the full level of detail, and <see cref="Levels"/> states each further level as the share of those triangles it draws. <see cref="Channels"/> holds the colour sets and the texture coordinates after the first, the second set among them.</remarks>
public sealed record ShapeData(string Name, int MaterialIndex, float[] Positions, float[] Normals, float[] Uvs, uint[] Indices, Vector3 Min, Vector3 Max, IReadOnlyList<string>? VertexAttributes = null, SkinData? Skin = null, int SkinCount = 0, float[]? Uvs1 = null, float[]? Tangents = null, int Bone = -1, IReadOnlyList<float>? Levels = null, IReadOnlyList<VertexChannel>? Channels = null)
{
    /// <summary>The names of the vertex attributes the shape carries (<c>_p0</c>, <c>_n0</c>, ...); empty when unknown.</summary>
    public IReadOnlyList<string> Attributes => VertexAttributes ?? [];

    public int VertexCount => Positions.Length / 3;
}

/// <summary>What bones pull on a shape's vertices: <see cref="Influences"/> slots per vertex, each a skeleton bone index and a weight (unused slots weigh 0). A shape that rides one bone has one slot of weight 1.</summary>
public sealed record SkinData(int Influences, int[] Bones, float[] Weights);

/// <summary>One material of a model: its shader, options and the textures bound to its samplers.</summary>
/// <remarks>
/// <see cref="Source"/> names the game's material this one was copied from since the file was opened, and is null for the file's own, so that two materials alike in everything else listed here are still told apart.
/// <see cref="SamplerAssigns"/> pairs each of the shader's samplers with the material's sampler that fills it, and <see cref="Params"/> holds the material's one- and four-component float parameters, a single value in X, and its texture matrices as scale X, scale Y, shift X and shift Y. <see cref="Turns"/> holds the turn of each texture matrix, in radians, and <see cref="Modes"/> the convention each is written in, as <see cref="TextureMatrix"/> numbers them.
/// <see cref="Parameters"/> and <see cref="RenderInfos"/> hold every shader parameter and render info whole, as an editor shows them.
/// </remarks>
public sealed record MaterialData(string Name, string ShaderArchive, string ShadingModel, IReadOnlyList<KeyValuePair<string, string>> Options, IReadOnlyList<MaterialTexture> Textures, int ParameterCount, int RenderInfoCount, bool Visible = true, AlphaClip? AlphaClip = null, string? Source = null,
    IReadOnlyList<KeyValuePair<string, string>>? SamplerAssigns = null, IReadOnlyList<KeyValuePair<string, Vector4>>? Params = null, MaterialBlend Blend = MaterialBlend.Opaque, IReadOnlyList<KeyValuePair<string, float>>? Turns = null, IReadOnlyList<KeyValuePair<string, int>>? Modes = null,
    IReadOnlyList<MaterialSetting>? Parameters = null, IReadOnlyList<MaterialSetting>? RenderInfos = null);

/// <summary>How a material's pixels are put over what is drawn behind them.</summary>
/// <remarks><see cref="Alpha"/> mixes the two by the pixel's alpha, and <see cref="Additive"/> adds the pixel's light to what is there.</remarks>
public enum MaterialBlend
{
    Opaque,
    Alpha,
    Additive,
}

/// <summary>A material's alpha test: a pixel is dropped unless its alpha passes <see cref="Function"/> (<c>never</c>, <c>less</c>, <c>equal</c>, <c>lequal</c>, <c>greater</c>, <c>notequal</c>, <c>gequal</c>, <c>always</c>) against <see cref="Reference"/>.</summary>
public sealed record AlphaClip(string Function, float Reference);

/// <summary>One texture a material uses: the shader's sampler name and the texture it is bound to.</summary>
public sealed record MaterialTexture(string Sampler, string Texture);

/// <summary>One texture a file uses, as the panels list it.</summary>
/// <remarks>
/// A <see cref="Shared"/> texture is not held by the model file: the game keeps it in a texture file of its own. <see cref="Stored"/> is the format it can be changed from, and null when it cannot be changed here.
/// <see cref="Source"/> is held for a texture made from a picture, or stored again, since the file was opened.
/// </remarks>
public sealed record TextureInfo(string Name, string Format, int Width, int Height, int Depth, int ArrayLength, int MipCount, bool Shared = false, StoredFormat? Stored = null, TextureSource? Source = null)
{
    // How the texture is stored, for a picture put in its place to be stored the same way.
    public StoredLayout? Layout { get; init; }

    // A BNTX with the texture in it, for a shared texture added or replaced here: nothing on disk has it yet in this form.
    public byte[]? Held { get; init; }
}
