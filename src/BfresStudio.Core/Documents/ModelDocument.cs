using System.Numerics;

namespace BfresStudio;

/// <summary>What one opened model file holds, in the form the panels and the renderer read: the file's identity, its models, and its textures.</summary>
/// <remarks>
/// Plain data from the importer; edits make a new document through <see cref="Editor"/>. <see cref="Images"/> holds decoded textures the file carries or names. Geometry is in bind pose and model
/// space, moved by <see cref="SkinData"/> at <see cref="FramesPerSecond"/>.
/// </remarks>
public sealed record ModelDocument(string Path, string Platform, string Version, IReadOnlyList<ModelData> Models, IReadOnlyList<TextureInfo> Textures, IReadOnlyList<TextureImage>? Images = null, IModelEditor? Editor = null, IReadOnlyList<AnimationClip>? Animations = null)
{
    public float FramesPerSecond { get; init; } = Playback.FramesPerSecond;

    public string Name => System.IO.Path.GetFileName(Path);

    // True when a texture kept outside the model file was changed, so the file alone doesn't show the model.
    public bool HasHeldTextures => Textures.Any(t => t.Held is not null);

    public int ShapeCount => Models.Sum(m => m.Shapes.Count);

    public int MaterialCount => Models.Sum(m => m.Materials.Count);

    public int TriangleCount => Models.Sum(m => m.Shapes.Sum(s => s.Indices.Length / 3));

    // A zero box at the origin when nothing is drawn.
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
/// <remarks>
/// <see cref="Uvs1"/> and <see cref="Tangents"/> are null when absent; <see cref="Bone"/> is -1 for none. <see cref="Indices"/> is full detail, <see cref="Levels"/> each lower level's share of
/// triangles, and <see cref="Channels"/> the colour sets and later uvs.
/// </remarks>
public sealed record ShapeData(string Name, int MaterialIndex, float[] Positions, float[] Normals, float[] Uvs, uint[] Indices, Vector3 Min, Vector3 Max, IReadOnlyList<string>? VertexAttributes = null, SkinData? Skin = null, int SkinCount = 0, float[]? Uvs1 = null, float[]? Tangents = null, int Bone = -1, IReadOnlyList<float>? Levels = null, IReadOnlyList<VertexChannel>? Channels = null)
{
    // _p0, _n0 and so on; empty when unknown.
    public IReadOnlyList<string> Attributes => VertexAttributes ?? [];

    public int VertexCount => Positions.Length / 3;
}

/// <summary>What bones pull on a shape's vertices: <see cref="Influences"/> slots per vertex, each a skeleton bone index and a weight (unused slots weigh 0). A shape that rides one bone has one slot of weight 1.</summary>
public sealed record SkinData(int Influences, int[] Bones, float[] Weights);

/// <summary>One material of a model: its shader, options and the textures bound to its samplers.</summary>
/// <remarks>
/// <see cref="Source"/> is the game material this was copied from since opening (null for the file's own), telling identical materials apart. <see cref="SamplerAssigns"/> maps shader samplers to
/// material samplers. <see cref="Params"/> holds 1 and 4 component floats (single values in X) and texture matrices as scale XY and shift XY, with <see cref="Turns"/> in radians and
/// <see cref="Modes"/> as <see cref="TextureMatrix"/> numbers them. <see cref="Parameters"/> and <see cref="RenderInfos"/> are whole, for editing.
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
/// <remarks>
/// <see cref="Layer"/> is the layer of an array, or slice of a volume, the viewport shows for the slot. The game's shaders choose that themselves, so it is not saved. <see cref="Shown"/> is the name the viewport's
/// picture of it goes by.
/// </remarks>
public sealed record MaterialTexture(string Sampler, string Texture, int Layer = 0)
{
    public string Shown => Layer > 0 && Texture.Length > 0 ? $"{Layer}:{Texture}" : Texture;
}

/// <summary>One texture a file uses, as the panels list it.</summary>
/// <remarks>
/// A <see cref="Shared"/> texture is not held by the model file: the game keeps it in a texture file of its own. <see cref="Stored"/> is the format it can be changed from, and null when it cannot be changed here.
/// <see cref="Source"/> is held for a texture made from a picture, or stored again, since the file was opened.
/// </remarks>
public sealed record TextureInfo(string Name, string Format, int Width, int Height, int Depth, int ArrayLength, int MipCount, bool Shared = false, StoredFormat? Stored = null, TextureSource? Source = null)
{
    // A replacement picture is stored the same way.
    public StoredLayout? Layout { get; init; }

    // An array of pictures (a cube map's faces among them), one of which is shown and replaced at a time.
    public bool Layered => ArrayLength > 1 && Depth <= 1;

    // Layers of an array, or slices of a volume, which can be looked at one by one.
    public int Steps => Depth > 1 ? Depth : ArrayLength;

    // A BNTX holding a shared texture added or changed here, which nothing on disk has yet.
    public byte[]? Held { get; init; }

    // The game's BNTX or TXTG a shared texture was read from.
    public byte[]? Original { get; init; }
}
