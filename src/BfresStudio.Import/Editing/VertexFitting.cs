using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Switch.Clusters;

namespace BfresStudio.Import;

/// <summary>What was done to an object's vertex data to suit a material: what it has now, and the steps back and forward.</summary>
/// <remarks>
/// An object can be given more bones per vertex and the attributes a material reads that the studio can make (see <see cref="VertexAttributes"/>), each as a stream of its own at the end of the object's
/// vertex buffer. A clustered object cannot be changed.
/// </remarks>
internal sealed record VertexFitting(Shape Shape, int SkinCount, string[] Attributes, Action Revert, Action Reapply)
{
    // Raises the object's skin count to the one asked for (-1 keeps it) and makes the vertex data a material reads that it lacks. The change is made at once.
    public static VertexFitting Of(ResModel model, Shape shape, int skin, IEnumerable<string> read)
    {
        if (shape.Cluster is { } cluster) return Unfitted(shape, cluster, skin, read);
        if (shape.VertexBufferIndex >= model.VertexBuffers.Count) throw new InvalidOperationException("The object has no vertex data.");
        VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
        int skinWas = shape.VertexSkinCount, skinNow = skin < 0 ? skinWas : skin;
        if (skinNow != skinWas && (skinNow < skinWas || skinNow > SkinFit.Ceiling(skinWas))) throw new InvalidOperationException($"An object with {skinWas} bones per vertex cannot be given {skinNow}.");
        byte bufferSkinWas = buffer.VertexSkinCount;
        List<(string Name, VertexAttrib Attrib, VertexStream Stream)> made = MakeAttributes(shape, buffer, read);
        Action reapply = () =>
        {
            shape.VertexSkinCount = (byte)skinNow;
            if (skinNow != skinWas) buffer.VertexSkinCount = (byte)skinNow;
            foreach (var m in made)
            {
                buffer.Attributes.Add(m.Name, m.Attrib);
                buffer.Streams.Add(m.Stream);
            }
        };
        reapply();
        return new VertexFitting(shape, skinNow, [.. buffer.Attributes.Keys], () =>
        {
            shape.VertexSkinCount = (byte)skinWas;
            buffer.VertexSkinCount = bufferSkinWas;
            for (int i = made.Count - 1; i >= 0; i--)
            {
                buffer.Streams.Remove(made[i].Stream);
                buffer.Attributes.Remove(made[i].Name);
            }
        }, reapply);
    }

    // A clustered object's vertex data is packed in its block, which the studio does not write, so it takes only a material that needs nothing added to it.
    private static VertexFitting Unfitted(Shape shape, ClusterMesh cluster, int skin, IEnumerable<string> read)
    {
        string[] has = [.. ClusterBuffers.Unpack(cluster).Buffer.Attributes.Keys];
        string cannot = $"{shape.Name} is a clustered object, whose vertex data the studio cannot change";
        if (skin >= 0 && skin != shape.VertexSkinCount) throw new InvalidOperationException($"{cannot}, so it cannot be skinned. Import a model to replace the object.");
        IReadOnlyList<string> lacking = VertexAttributes.Missing(read, has);
        if (lacking.Count > 0) throw new InvalidOperationException($"{cannot}, and the material reads {string.Join(", ", lacking)}, which it lacks. Import a model to replace the object.");
        return new VertexFitting(shape, shape.VertexSkinCount, has, () => { }, () => { });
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
            ShapeReader.Attribute? p = ShapeReader.Find(buffer, "_p0"), n = ShapeReader.Find(buffer, "_n0"), u = ShapeReader.Find(buffer, "_u0");
            Span<uint> words = stackalloc uint[4];
            for (int v = 0; v < count; v++)
            {
                if (p is { } pa) { pa.Read(v, words); ShapeReader.Store(positions, v, 3, words); }
                if (n is { } na) { na.Read(v, words); ShapeReader.Store(normals, v, 3, words); }
                if (u is { } ua) { ua.Read(v, words); ShapeReader.Store(uvs, v, 2, words); }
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
                if (ShapeReader.Find(buffer, "_p0") is null || ShapeReader.Find(buffer, "_n0") is null) continue;
                Load();
                tangents ??= TangentFrames.Tangents(positions!, normals!, uvs!, [.. shape.Meshes.SelectMany(mesh => ShapeReader.Indices(mesh, count))]);
                Make(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(name == "_t0" ? tangents : TangentFrames.Bitangents(normals!, tangents)));
            }
            else if (name[1] == 'c') Make(name, GX2AttribFormat.Format_8_8_8_8_UNorm, 4, Enumerable.Repeat((byte)255, count * 4).ToArray());
            else
            {
                if (ShapeReader.Find(buffer, "_u0") is null) continue;
                Load();
                Make(name, GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(uvs!));
            }
        }

        return made;
    }
}
