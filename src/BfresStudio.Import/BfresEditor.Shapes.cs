using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

// Adding objects (shapes with their vertex buffers) to a model.
public sealed partial class BfresEditor
{
    // New shapes go at the end of the model, each with a vertex buffer of its own and one stream an attribute, laid out the way the game's shaders read the standard attributes: float positions, normals
    // and texture coordinates and, for a smoothly skinned shape, four indices among the skeleton's matrices and four byte weights. A rigidly skinned one has a single index per vertex. Each level of
    // detail has its own run of the buffer's vertices, one run after another.
    private (ModelDocument, Action, Action) AddShapesTo(ModelDocument doc, AddShapes e)
    {
        ResModel model = ModelAt(e.Model);
        if (e.Shapes.Count == 0) throw new InvalidOperationException("There is nothing to add.");
        Skeleton skeleton = model.Skeleton;
        if (skeleton.Bones.Count == 0) throw new InvalidOperationException("The model has no bones, and every object needs one to ride.");
        if (!_order.TryGetValue(e.Model, out List<int>? order)) _order[e.Model] = order = [.. Enumerable.Range(0, model.Shapes.Count)];
        Matrix4x4[] world = BfresImporter.WorldMatrices(skeleton);
        // A new object is laid out like an ordinary one of the model's, which a clustered one is not.
        Shape? template = model.Shapes.Values.FirstOrDefault(s => s.Cluster is null);
        VertexBuffer? bufferTemplate = template is not null && template.VertexBufferIndex < model.VertexBuffers.Count ? model.VertexBuffers[template.VertexBufferIndex] : null;
        Dictionary<string, int> boneOf = [];
        for (int i = 0; i < skeleton.Bones.Count; i++) boneOf.TryAdd(skeleton.Bones.Keys[i], i);
        Dictionary<int, int> matrixOfBone = [];
        for (int m = 0; m < skeleton.NumSmoothMatrices && m < skeleton.MatrixToBoneList.Count; m++) matrixOfBone.TryAdd(skeleton.MatrixToBoneList[m], m);
        int rigid = Math.Clamp(e.RigidBone, 0, skeleton.Bones.Count - 1);

        List<(string Key, Shape Shape, VertexBuffer Buffer)> made = [];
        HashSet<string> taken = [.. model.Shapes.Keys];
        foreach (NewShape source in e.Shapes)
        {
            if (source.MaterialIndex < 0 || source.MaterialIndex >= model.Materials.Count) throw new InvalidOperationException($"{source.Name} names a material the model does not have.");
            string stem = source.Name.Trim().Length == 0 ? "Object" : source.Name.Trim(), key = stem;
            for (int n = 1; !taken.Add(key); n++) key = $"{stem}_{n}";
            made.Add(Build(source, key, skeleton, world, boneOf, matrixOfBone, source.RigidBoneName is { } rn && boneOf.TryGetValue(rn, out int rb) ? rb : rigid, template, bufferTemplate, model.VertexBuffers.Count + made.Count, file.Version.Major));
        }

        int firstShape = model.Shapes.Count, firstBuffer = model.VertexBuffers.Count;
        uint total = model.TotalVertexCount;
        uint added = (uint)made.Sum(m => m.Buffer.VertexCount);
        Action reapply = () =>
        {
            foreach ((string key, Shape shape, VertexBuffer buffer) in made)
            {
                model.VertexBuffers.Add(buffer);
                model.Shapes.Add(key, shape);
                order.Add(-1);
            }

            model.TotalVertexCount = total + added;
        };
        reapply();
        Matrix4x4[] posed = BfresImporter.WorldMatrices(skeleton);
        ModelData data = doc.Models[e.Model];
        ModelData changed = data with { Shapes = [.. data.Shapes, .. made.Select(m => BfresImporter.Shape(model, m.Shape, posed))] };
        return (doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () =>
        {
            for (int i = made.Count - 1; i >= 0; i--)
            {
                model.Shapes.RemoveAt(firstShape + i);
                model.VertexBuffers.RemoveAt(firstBuffer + i);
                order.RemoveAt(order.Count - 1);
            }

            model.TotalVertexCount = total;
        }, reapply);
    }

    private const uint HasVertexBuffer = 2;

    private static (string, Shape, VertexBuffer) Build(NewShape source, string key, Skeleton skeleton, Matrix4x4[] world, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone,
        int rigidBone, Shape? template, VertexBuffer? bufferTemplate, int bufferIndex, int version)
    {
        int count = source.Positions.Length / 3;
        if (count == 0 || source.Indices.Length < 3) throw new InvalidOperationException($"{source.Name} has no triangles.");
        if (source.Indices.Any(i => i >= count)) throw new InvalidOperationException($"{source.Name} has a triangle that names a vertex it does not have.");
        float[] positions = source.Positions, normals = source.Normals.Length == count * 3 ? source.Normals : new float[count * 3];
        float[] uvs = source.Uvs.Length == count * 2 ? source.Uvs : new float[count * 2];

        ShapeSkin skin = ShapeSkin.Of(source, normals, skeleton, world, boneOf, matrixOfBone, rigidBone);
        (positions, normals) = (skin.Positions, skin.Normals);
        int influences = skin.Influences;

        ShapeLevels levels = ShapeLevels.Of(source);
        VertexBuffer buffer = new()
        {
            VertexCount = (uint)levels.Vertices.Count,
            VertexSkinCount = (byte)influences,
            GpuBufferAlignment = bufferTemplate?.GpuBufferAlignment ?? 8,
            Flags = bufferTemplate?.Flags ?? 0,
        };
        uint access = bufferTemplate is { Streams.Count: > 0 } ? bufferTemplate.Streams[0].GpuAccessFlags : 0;
        void Add(string name, GX2AttribFormat format, int stride, byte[] data)
        {
            buffer.Attributes.Add(name, new VertexAttrib { Name = name, Format = format, Offset = 0, BufferIndex = (ushort)buffer.Streams.Count });
            buffer.Streams.Add(new VertexStream { Stride = (ushort)stride, GpuAccessFlags = access, Data = data });
        }

        Add("_p0", GX2AttribFormat.Format_32_32_32_Single, 12, ChannelStreams.Floats(positions));
        Add("_n0", GX2AttribFormat.Format_32_32_32_Single, 12, ChannelStreams.Floats(normals));
        Add("_u0", GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(uvs));
        // The game's shaders also read a tangent (for normal maps), made from the texture coordinates.
        float[] tangents = TangentFrames.Tangents(positions, normals, uvs, source.Indices);
        Add("_t0", GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(tangents));
        IReadOnlyList<VertexChannel> channels = source.Channels ?? White(bufferTemplate, count);
        foreach (VertexChannel channel in channels)
        {
            if (channel.Values.Length != count * channel.Width) throw new InvalidOperationException($"{source.Name} does not give every vertex a value of {channel.Name}.");
            (GX2AttribFormat format, int stride, byte[] data) = ChannelStreams.Of(channel);
            Add(channel.Name, format, stride, data);
        }

        foreach ((string name, float[] values) in Frames(source, positions, normals, tangents, channels.FirstOrDefault(c => c.Name == "_u1")?.Values ?? uvs))
            Add(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(values));
        if (skin.Matrices is { } matrices)
        {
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

        levels.Arrange(buffer);
        Shape shape = new()
        {
            Name = key,
            // Every ordinary shape of the games says it has a vertex buffer.
            Flags = template?.Flags ?? HasVertexBuffer,
            MaterialIndex = (ushort)source.MaterialIndex,
            BoneIndex = (ushort)rigidBone,
            VertexBufferIndex = (ushort)bufferIndex,
            VertexSkinCount = (byte)influences,
            Reserved = template?.Reserved ?? 0,
            SkinBoneIndices = [.. skin.Followed],
            Meshes = [.. Enumerable.Range(0, levels.Count).Select(levels.Mesh)],
        };
        new ShapeBounds(skin, skeleton).Put(shape, levels, version);
        return (key, shape, buffer);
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

    // The attributes a material reads that the object lacks and the studio can make (see VertexAttributes), each as a stream of its own at the end of the object's vertex buffer. They are made from the object's own
    // vertex data, in the space it is stored in: a tangent and a bitangent from positions, normals and texture coordinates, white for a vertex colour and a copy of the first texture coordinates for another set.
    private static List<(string Name, VertexAttrib Attrib, VertexStream Stream)> MakeAttributes(Shape shape, VertexBuffer buffer, IEnumerable<string> read)
    {
        List<(string, VertexAttrib, VertexStream)> made = [];
        int count = (int)buffer.VertexCount;
        // An object with no vertices (the games keep some as placeholders) has nothing to give data to.
        if (count == 0) return made;
        float[]? positions = null, normals = null, uvs = null, tangents = null;
        uint access = buffer.Streams.Count > 0 ? buffer.Streams[0].GpuAccessFlags : 0;
        void Load()
        {
            if (positions is not null) return;
            positions = new float[count * 3];
            normals = new float[count * 3];
            uvs = new float[count * 2];
            BfresImporter.Attribute? p = BfresImporter.Find(buffer, "_p0"), n = BfresImporter.Find(buffer, "_n0"), u = BfresImporter.Find(buffer, "_u0");
            Span<uint> words = stackalloc uint[4];
            for (int v = 0; v < count; v++)
            {
                if (p is { } pa) { pa.Read(v, words); BfresImporter.Store(positions, v, 3, words); }
                if (n is { } na) { na.Read(v, words); BfresImporter.Store(normals, v, 3, words); }
                if (u is { } ua) { ua.Read(v, words); BfresImporter.Store(uvs, v, 2, words); }
            }
        }

        void Make(string name, GX2AttribFormat format, int stride, byte[] data)
        {
            made.Add((name, new VertexAttrib { Name = name, Format = format, Offset = 0, BufferIndex = (ushort)(buffer.Streams.Count + made.Count) }, new VertexStream { Stride = (ushort)stride, GpuAccessFlags = access, Data = data }));
        }

        foreach (string name in read.Distinct())
        {
            if (buffer.Attributes.ContainsKey(name) || !VertexAttributes.CanMake(name)) continue;
            if (name is "_t0" or "_b0")
            {
                if (BfresImporter.Find(buffer, "_p0") is null || BfresImporter.Find(buffer, "_n0") is null) continue;
                Load();
                tangents ??= TangentFrames.Tangents(positions!, normals!, uvs!, [.. shape.Meshes.SelectMany(mesh => BfresImporter.Indices(mesh, count))]);
                Make(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(name == "_t0" ? tangents : TangentFrames.Bitangents(normals!, tangents)));
            }
            else if (name[1] == 'c') Make(name, GX2AttribFormat.Format_8_8_8_8_UNorm, 4, Enumerable.Repeat((byte)255, count * 4).ToArray());
            else
            {
                if (BfresImporter.Find(buffer, "_u0") is null) continue;
                Load();
                Make(name, GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(uvs!));
            }
        }

        return made;
    }

    private static byte[] Words(ushort[] values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }
}
