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
    // and texture coordinates and, for a skinned shape, four indices among the skeleton's matrices and four byte weights.
    private (ModelDocument, Action, Action) AddShapesTo(ModelDocument doc, AddShapes e)
    {
        ResModel model = ModelAt(e.Model);
        if (e.Shapes.Count == 0) throw new InvalidOperationException("There is nothing to add.");
        Skeleton skeleton = model.Skeleton;
        if (skeleton.Bones.Count == 0) throw new InvalidOperationException("The model has no bones, and every object needs one to ride.");
        if (!_order.TryGetValue(e.Model, out List<int>? order)) _order[e.Model] = order = [.. Enumerable.Range(0, model.Shapes.Count)];
        Matrix4x4[] world = BfresImporter.WorldMatrices(skeleton);
        Shape? template = model.Shapes.Values.FirstOrDefault();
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

    private static (string, Shape, VertexBuffer) Build(NewShape source, string key, Skeleton skeleton, Matrix4x4[] world, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone,
        int rigidBone, Shape? template, VertexBuffer? bufferTemplate, int bufferIndex, int version)
    {
        int count = source.Positions.Length / 3;
        if (count == 0 || source.Indices.Length < 3) throw new InvalidOperationException($"{source.Name} has no triangles.");
        if (source.Indices.Any(i => i >= count)) throw new InvalidOperationException($"{source.Name} has a triangle that names a vertex it does not have.");
        float[] positions = source.Positions, normals = source.Normals.Length == count * 3 ? source.Normals : new float[count * 3];
        float[] uvs = source.Uvs.Length == count * 2 ? source.Uvs : new float[count * 2];

        // Skin: each vertex's weights are put on the bones of the model that are skinned to (those with a smooth matrix), merged, cut to the four strongest and made to add up to one. As in the games' own
        // files, a vertex names the matrices it follows by their places among the skeleton's, and the shape lists the bones those belong to.
        SortedSet<ushort> followed = [];
        ushort[]? matrices = null;
        byte[]? weightBytes = null;
        int influences = 0;
        bool skinned = source.Skin is { } && matrixOfBone.Count > 0;
        if (skinned)
        {
            NewSkin skin = source.Skin!;
            int[] boneMatrix = [.. skin.BoneNames.Select(name => MatrixFor(name, skeleton, boneOf, matrixOfBone))];
            int fallback = MatrixFor(skeleton.Bones.Keys[rigidBone], skeleton, boneOf, matrixOfBone);
            if (fallback < 0) fallback = matrixOfBone.Values.Min();
            matrices = new ushort[count * 4];
            weightBytes = new byte[count * 4];
            for (int v = 0; v < count; v++)
            {
                Dictionary<int, float> mine = [];
                for (int k = 0; k < skin.Influences; k++)
                {
                    float w = skin.Weights[v * skin.Influences + k];
                    int bone = skin.Bones[v * skin.Influences + k];
                    if (w <= 0f || (uint)bone >= (uint)boneMatrix.Length || boneMatrix[bone] < 0) continue;
                    mine[boneMatrix[bone]] = mine.GetValueOrDefault(boneMatrix[bone]) + w;
                }

                if (mine.Count == 0) mine[fallback] = 1f;
                var top = mine.OrderByDescending(p => p.Value).ThenBy(p => p.Key).Take(4).ToArray();
                float sum = top.Sum(p => p.Value);
                int left = 255;
                for (int k = 0; k < top.Length; k++)
                {
                    followed.Add(skeleton.MatrixToBoneList[top[k].Key]);
                    int weight = k == top.Length - 1 ? left : (int)MathF.Round(top[k].Value / sum * 255f);
                    weight = Math.Clamp(weight, 0, left);
                    left -= weight;
                    matrices[v * 4 + k] = (ushort)top[k].Key;
                    weightBytes[v * 4 + k] = (byte)weight;
                }

                influences = Math.Max(influences, top.Length);
            }

            influences = Math.Max(influences, 2);
        }
        else
        {
            // An object that is not skinned rides one bone, so its vertices are kept in that bone's space.
            if (!Matrix4x4.Invert(world[rigidBone], out Matrix4x4 inverse)) inverse = Matrix4x4.Identity;
            positions = new float[count * 3];
            normals = [.. normals];
            for (int v = 0; v < count; v++)
            {
                Vector3 p = Vector3.Transform(new Vector3(source.Positions[v * 3], source.Positions[v * 3 + 1], source.Positions[v * 3 + 2]), inverse);
                Vector3 n = Vector3.TransformNormal(new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), inverse);
                if (n != Vector3.Zero) n = Vector3.Normalize(n);
                (positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]) = (p.X, p.Y, p.Z);
                (normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]) = (n.X, n.Y, n.Z);
            }
        }

        VertexBuffer buffer = new()
        {
            VertexCount = (uint)count,
            VertexSkinCount = (byte)(skinned ? influences : 0),
            GpuBufferAlignment = bufferTemplate?.GpuBufferAlignment ?? 8,
            Flags = bufferTemplate?.Flags ?? 0,
        };
        uint access = bufferTemplate is { Streams.Count: > 0 } ? bufferTemplate.Streams[0].GpuAccessFlags : 0;
        void Add(string name, GX2AttribFormat format, int stride, byte[] data)
        {
            buffer.Attributes.Add(name, new VertexAttrib { Name = name, Format = format, Offset = 0, BufferIndex = (ushort)buffer.Streams.Count });
            buffer.Streams.Add(new VertexStream { Stride = (ushort)stride, GpuAccessFlags = access, Data = data });
        }

        Add("_p0", GX2AttribFormat.Format_32_32_32_Single, 12, Floats(positions));
        Add("_n0", GX2AttribFormat.Format_32_32_32_Single, 12, Floats(normals));
        Add("_u0", GX2AttribFormat.Format_32_32_Single, 8, Floats(uvs));
        // The game's shaders also read a tangent (for normal maps) and, on most models, a vertex colour that multiplies the light; read as zeros they draw black, so make a tangent from the
        // texture coordinates and give the colours the template shape has full white.
        Add("_t0", GX2AttribFormat.Format_32_32_32_32_Single, 16, Floats(Tangents(positions, normals, uvs, source.Indices)));
        // With no shape left to copy from (a replaced model), both colour sets the game uses are given.
        foreach (string colour in bufferTemplate is null ? ["_c0", "_c1"] : bufferTemplate.Attributes.Keys.Where(k => k.StartsWith("_c", StringComparison.Ordinal)))
            Add(colour, GX2AttribFormat.Format_8_8_8_8_UNorm, 4, Enumerable.Repeat((byte)255, count * 4).ToArray());
        if (skinned)
        {
            // A skeleton with more matrices than a byte counts needs wider indices.
            if (matrices!.Max() > byte.MaxValue) Add("_i0", GX2AttribFormat.Format_16_16_16_16_UInt, 8, Words(matrices!));
            else Add("_i0", GX2AttribFormat.Format_8_8_8_8_UInt, 4, [.. matrices!.Select(m => (byte)m)]);
            Add("_w0", GX2AttribFormat.Format_8_8_8_8_UNorm, 4, weightBytes!);
        }

        (Vector3 min, Vector3 max) = Bounds(positions, source.Indices);
        Vector3 center = (min + max) / 2f, extent = (max - min) / 2f;
        bool wide = count > ushort.MaxValue;
        byte[] indices = new byte[source.Indices.Length * (wide ? 4 : 2)];
        for (int i = 0; i < source.Indices.Length; i++)
        {
            if (wide) BinaryPrimitives.WriteUInt32LittleEndian(indices.AsSpan(i * 4), source.Indices[i]);
            else BinaryPrimitives.WriteUInt16LittleEndian(indices.AsSpan(i * 2), (ushort)source.Indices[i]);
        }

        float radius = extent.Length();
        Shape shape = new()
        {
            Name = key,
            Flags = template?.Flags ?? 0,
            MaterialIndex = (ushort)source.MaterialIndex,
            BoneIndex = (ushort)rigidBone,
            VertexBufferIndex = (ushort)bufferIndex,
            VertexSkinCount = (byte)(skinned ? influences : 0),
            Reserved = template?.Reserved ?? 0,
            SkinBoneIndices = [.. followed],
            Meshes = [new Mesh { PrimitiveType = BfresSharp.Gx2.GX2PrimitiveType.Triangles, IndexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16, FirstVertex = 0, IndexData = indices, SubMeshes = [new SubMesh(0, (uint)source.Indices.Length)] }],
            SubMeshBoundings = [new Bounding(center, extent), new Bounding(center, extent)],
        };
        if (version >= 10) shape.BoundingRadii = [.. Enumerable.Repeat(new Vector4(center, radius), Math.Max(followed.Count, 1))];
        else shape.Radii = [radius];
        return (key, shape, buffer);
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
                tangents ??= Tangents(positions!, normals!, uvs!, BfresImporter.Indices(shape, count));
                if (name == "_t0") Make(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, Floats(tangents));
                else
                {
                    // The bitangent is the normal crossed with the tangent, turned by the handedness in the tangent's w.
                    float[] bitangents = new float[count * 4];
                    for (int v = 0; v < count; v++)
                    {
                        Vector3 b = Vector3.Cross(new Vector3(normals![v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), new Vector3(tangents[v * 4], tangents[v * 4 + 1], tangents[v * 4 + 2])) * tangents[v * 4 + 3];
                        (bitangents[v * 4], bitangents[v * 4 + 1], bitangents[v * 4 + 2], bitangents[v * 4 + 3]) = (b.X, b.Y, b.Z, 1f);
                    }

                    Make(name, GX2AttribFormat.Format_32_32_32_32_Single, 16, Floats(bitangents));
                }
            }
            else if (name[1] == 'c') Make(name, GX2AttribFormat.Format_8_8_8_8_UNorm, 4, Enumerable.Repeat((byte)255, count * 4).ToArray());
            else
            {
                if (BfresImporter.Find(buffer, "_u0") is null) continue;
                Load();
                Make(name, GX2AttribFormat.Format_32_32_Single, 8, Floats(uvs!));
            }
        }

        return made;
    }

    // The smooth matrix of the named bone, or of the nearest bone above it that has one; -1 when the skeleton has no bone of that name.
    private static int MatrixFor(string name, Skeleton skeleton, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone)
    {
        if (!boneOf.TryGetValue(name, out int bone)) return -1;
        for (int guard = 0; bone >= 0 && guard <= skeleton.Bones.Count; guard++)
        {
            if (matrixOfBone.TryGetValue(bone, out int matrix)) return matrix;
            bone = skeleton.Bones.Values[bone].ParentIndex;
        }

        return -1;
    }

    // One tangent (xyz, handedness in w) per vertex: the direction U grows along the surface, made square to the normal.
    private static float[] Tangents(float[] positions, float[] normals, float[] uvs, uint[] indices)
    {
        int count = positions.Length / 3;
        Vector3[] sum = new Vector3[count];
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = (int)indices[t], b = (int)indices[t + 1], c = (int)indices[t + 2];
            Vector3 p0 = new(positions[a * 3], positions[a * 3 + 1], positions[a * 3 + 2]);
            Vector3 e1 = new Vector3(positions[b * 3], positions[b * 3 + 1], positions[b * 3 + 2]) - p0, e2 = new Vector3(positions[c * 3], positions[c * 3 + 1], positions[c * 3 + 2]) - p0;
            float du1 = uvs[b * 2] - uvs[a * 2], dv1 = uvs[b * 2 + 1] - uvs[a * 2 + 1], du2 = uvs[c * 2] - uvs[a * 2], dv2 = uvs[c * 2 + 1] - uvs[a * 2 + 1];
            float det = du1 * dv2 - du2 * dv1;
            if (MathF.Abs(det) < 1e-12f) continue;
            Vector3 tangent = (e1 * dv2 - e2 * dv1) / det;
            sum[a] += tangent;
            sum[b] += tangent;
            sum[c] += tangent;
        }

        float[] result = new float[count * 4];
        for (int v = 0; v < count; v++)
        {
            Vector3 n = new(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), t = sum[v] - n * Vector3.Dot(n, sum[v]);
            if (t.LengthSquared() < 1e-12f) t = MathF.Abs(n.X) < 0.9f ? Vector3.Cross(n, Vector3.UnitX) : Vector3.Cross(n, Vector3.UnitY);
            t = t.LengthSquared() < 1e-12f ? Vector3.UnitX : Vector3.Normalize(t);
            (result[v * 4], result[v * 4 + 1], result[v * 4 + 2], result[v * 4 + 3]) = (t.X, t.Y, t.Z, 1f);
        }

        return result;
    }

    private static byte[] Words(ushort[] values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }

    private static byte[] Floats(float[] values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static (Vector3, Vector3) Bounds(float[] positions, uint[] indices)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (uint i in indices)
        {
            Vector3 p = new(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return (min, max);
    }
}
