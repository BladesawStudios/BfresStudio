using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

/// <summary>Makes the shape and the vertex buffer of an object that is being added to a model.</summary>
/// <remarks>
/// Each shape has a vertex buffer of its own and one stream an attribute, laid out the way the game's shaders read the standard attributes: float positions, normals and texture coordinates and, for a
/// smoothly skinned shape, four indices among the skeleton's matrices and four byte weights. A rigidly skinned one has a single index per vertex. Each level of detail has its own run of the buffer's
/// vertices, one run after another.
/// </remarks>
internal sealed class ShapeBuilder
{
    private const uint HasVertexBuffer = 2;

    private readonly Skeleton _skeleton;
    private readonly Matrix4x4[] _world;
    private readonly Dictionary<string, int> _boneOf = [];
    private readonly Dictionary<int, int> _matrixOfBone = [];
    private readonly Shape? _template;
    private readonly VertexBuffer? _bufferTemplate;
    private readonly int _version;

    public ShapeBuilder(ResModel model, int version)
    {
        _version = version;
        _skeleton = model.Skeleton;
        _world = BfresImporter.WorldMatrices(_skeleton);
        // A new object is laid out like an ordinary one of the model's, which a clustered one is not.
        _template = model.Shapes.Values.FirstOrDefault(s => s.Cluster is null);
        _bufferTemplate = _template is not null && _template.VertexBufferIndex < model.VertexBuffers.Count ? model.VertexBuffers[_template.VertexBufferIndex] : null;
        for (int i = 0; i < _skeleton.Bones.Count; i++) _boneOf.TryAdd(_skeleton.Bones.Keys[i], i);
        for (int m = 0; m < _skeleton.NumSmoothMatrices && m < _skeleton.MatrixToBoneList.Count; m++) _matrixOfBone.TryAdd(_skeleton.MatrixToBoneList[m], m);
    }

    // The object rides the bone it names, or the fallback where the model has none of that name.
    public (string Key, Shape Shape, VertexBuffer Buffer) Build(NewShape source, string key, int fallbackBone, int bufferIndex)
    {
        int count = source.Positions.Length / 3;
        if (count == 0 || source.Indices.Length < 3) throw new InvalidOperationException($"{source.Name} has no triangles.");
        if (source.Indices.Any(i => i >= count)) throw new InvalidOperationException($"{source.Name} has a triangle that names a vertex it does not have.");
        float[] normals = source.Normals.Length == count * 3 ? source.Normals : new float[count * 3];
        float[] uvs = source.Uvs.Length == count * 2 ? source.Uvs : new float[count * 2];
        int rigidBone = source.RigidBoneName is { } named && _boneOf.TryGetValue(named, out int bone) ? bone : fallbackBone;

        ShapeSkin skin = ShapeSkin.Of(source, normals, _skeleton, _world, _boneOf, _matrixOfBone, rigidBone);
        int influences = skin.Influences;

        ShapeLevels levels = ShapeLevels.Of(source);
        VertexBuffer buffer = new()
        {
            VertexCount = (uint)levels.Vertices.Count,
            VertexSkinCount = (byte)influences,
            GpuBufferAlignment = _bufferTemplate?.GpuBufferAlignment ?? 8,
            Flags = _bufferTemplate?.Flags ?? 0,
        };
        Fill(buffer, source, skin, uvs);
        levels.Arrange(buffer);
        Shape shape = new()
        {
            Name = key,
            // Every ordinary shape of the games says it has a vertex buffer.
            Flags = _template?.Flags ?? HasVertexBuffer,
            MaterialIndex = (ushort)source.MaterialIndex,
            BoneIndex = (ushort)rigidBone,
            VertexBufferIndex = (ushort)bufferIndex,
            VertexSkinCount = (byte)influences,
            Reserved = _template?.Reserved ?? 0,
            SkinBoneIndices = [.. skin.Followed],
            Meshes = [.. Enumerable.Range(0, levels.Count).Select(levels.Mesh)],
        };
        new ShapeBounds(skin, _skeleton).Put(shape, levels, _version);
        return (key, shape, buffer);
    }

    private void Fill(VertexBuffer buffer, NewShape source, ShapeSkin skin, float[] uvs)
    {
        int count = source.Positions.Length / 3;
        float[] positions = skin.Positions, normals = skin.Normals;
        uint access = _bufferTemplate is { Streams.Count: > 0 } ? _bufferTemplate.Streams[0].GpuAccessFlags : 0;
        void Add(string name, GX2AttribFormat format, int stride, byte[] data) => Put(buffer, name, format, stride, access, data);

        Add("_p0", GX2AttribFormat.Format_32_32_32_Single, 12, ChannelStreams.Floats(positions));
        Add("_n0", GX2AttribFormat.Format_32_32_32_Single, 12, ChannelStreams.Floats(normals));
        Add("_u0", GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(uvs));
        // The game's shaders also read a tangent (for normal maps), made from the texture coordinates.
        float[] tangents = TangentFrames.Tangents(positions, normals, uvs, source.Indices);
        Add("_t0", GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(tangents));
        IReadOnlyList<VertexChannel> channels = source.Channels ?? White(_bufferTemplate, count);
        foreach (VertexChannel channel in channels)
        {
            if (channel.Values.Length != count * channel.Width) throw new InvalidOperationException($"{source.Name} does not give every vertex a value of {channel.Name}.");
            (GX2AttribFormat format, int stride, byte[] data) = ChannelStreams.Of(channel);
            Add(channel.Name, format, stride, data);
        }

        foreach ((string name, float[] values) in Frames(source, positions, normals, tangents, channels.FirstOrDefault(c => c.Name == "_u1")?.Values ?? uvs))
            Add(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(values));
        AddSkin(buffer, skin, access);
    }

    private static void AddSkin(VertexBuffer buffer, ShapeSkin skin, uint access)
    {
        void Add(string name, GX2AttribFormat format, int stride, byte[] data) => Put(buffer, name, format, stride, access, data);
        if (skin.Matrices is not { } matrices) return;
        // A skeleton with more matrices than a byte counts needs wider indices.
        bool broad = matrices.Max() > byte.MaxValue;
        byte[] named = broad ? Words(matrices) : [.. matrices.Select(m => (byte)m)];
        if (skin.Weights is not { } weights) Add("_i0", broad ? GX2AttribFormat.Format_16_UInt : GX2AttribFormat.Format_8_UInt, broad ? 2 : 1, named);
        else
        {
            Add("_i0", broad ? GX2AttribFormat.Format_16_16_16_16_UInt : GX2AttribFormat.Format_8_8_8_8_UInt, broad ? 8 : 4, named);
            Add("_w0", GX2AttribFormat.Format_8_8_8_8_UNorm, 4, weights);
        }
    }

    private static void Put(VertexBuffer buffer, string name, GX2AttribFormat format, int stride, uint access, byte[] data)
    {
        buffer.Attributes.Add(name, new VertexAttrib { Name = name, Format = format, Offset = 0, BufferIndex = (ushort)buffer.Streams.Count });
        buffer.Streams.Add(new VertexStream { Stride = (ushort)stride, GpuAccessFlags = access, Data = data });
    }

    // The colour sets of an object that states none: those the template shape has, or both the games use where none is left to copy from, all full white. A shader reading a colour as zeros draws black.
    private static List<VertexChannel> White(VertexBuffer? template, int count) =>
        [.. (template is null ? ["_c0", "_c1"] : template.Attributes.Keys.Where(VertexChannel.IsColour)).Select(name => new VertexChannel(name, [.. Enumerable.Repeat(1f, count * 4)]))];

    // The further tangent space attributes a new object is to have; those of the second set follow its texture coordinates.
    private static IEnumerable<(string Name, float[] Values)> Frames(NewShape source, float[] positions, float[] normals, float[] tangents, float[] second)
    {
        IReadOnlyList<string> wanted = source.Frames ?? [];
        if (wanted.Contains("_b0")) yield return ("_b0", TangentFrames.Bitangents(normals, tangents));
        if (!wanted.Contains("_t1") && !wanted.Contains("_b1")) yield break;
        float[] others = TangentFrames.Tangents(positions, normals, second, source.Indices);
        if (wanted.Contains("_t1")) yield return ("_t1", others);
        if (wanted.Contains("_b1")) yield return ("_b1", TangentFrames.Bitangents(normals, others));
    }

    private static byte[] Words(ushort[] values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }
}
