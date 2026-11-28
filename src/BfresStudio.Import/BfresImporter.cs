using System.Buffers.Binary;
using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;
using BntxSharp;
using OwlRenderingSharp.Content.Geometry;

namespace BfresStudio.Import;

/// <summary>Reads a BFRES file into a <see cref="ModelDocument"/>: every model's shapes posed in the bind pose, its materials, and the textures the file carries.</summary>
/// <remarks>
/// Vertex attributes are decoded with the content library's <see cref="VertexDecoder"/>, so every format the game's models use reads the same here as it does in the renderer. Only the
/// Switch layout is read; a Wii U file raises <see cref="InvalidDataException"/> with a message the UI shows. A shape draws its first mesh (the highest level of detail) as triangle
/// lists. A shape with no bone binding (skin count 0) is moved by its own bone's world matrix, a rigidly skinned one (count 1) by the bone each vertex names, and a smoothly skinned one
/// (two or more) is already in model space. Normals are rotated by the same matrix.
/// </remarks>
public static class BfresImporter
{
    public static ModelDocument Load(string path, IEnumerable<string> romfsPaths)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        return LoadBytes(ModelFiles.ReadBytes(path, folders), path, folders);
    }

    /// <summary>Reads model bytes as <see cref="Load"/> reads a file, with the game's textures and example models found from the path: for a model as it would be written, not as it is on disk.</summary>
    public static ModelDocument LoadBytes(byte[] bytes, string path, IEnumerable<string> romfsPaths)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        string? romfs = GameFolders.Find(path) ?? folders.FirstOrDefault(GameFolders.Is);
        if (romfs is null) return Read(bytes, path);
        // Textures the file does not carry are looked up by name in the game's Tex folder, as the game does.
        using BfShaderSharp.Assets.RomfsFiles files = new(romfs);
        BfShaderSharp.Assets.UnifyTex unify = BfShaderSharp.Assets.UnifyTex.Load(files);
        // A Breath of the Wild model keeps its own textures as BNTX files inside its Tex.sbfres, Tex1.sbfres and so on beside it in the Model folder.
        Lazy<Dictionary<string, byte[]>> own = new(() => OwnTextures(romfs, BfShaderSharp.Assets.RomfsFiles.StemOf(path)));
        // A mod's own textures come before the game's: the model's mod root (from where the file is) is looked in first, so each mod sees its own version of a texture.
        string? mod = GameFolders.ModRoot(path);
        return Read(bytes, path, name =>
        {
            if (own.Value.TryGetValue(name, out byte[]? embedded)) return embedded;
            if (mod is not null && ModTextureFile(mod, name) is { } modded) return ModelFiles.ReadBytes(modded, [romfs]);
            string? file = TextureFile(romfs, files, name) ?? (unify.TargetOf(name) is { } target ? TextureFile(romfs, files, target) : null);
            return file is null ? null : files.Read(file);
        }, files.ExternalNames(), ReadModel(romfs));
    }

    // The BNTX files of a model's Tex files by the name of each texture in them, each file once under every name it holds.
    private static Dictionary<string, byte[]> OwnTextures(string romfs, string stem)
    {
        Dictionary<string, byte[]> byName = new(StringComparer.Ordinal);
        foreach (string texFile in Directory.Exists(Path.Combine(romfs, "Model")) ? Directory.EnumerateFiles(Path.Combine(romfs, "Model"), stem + ".Tex*.sbfres").Order(StringComparer.Ordinal) : Enumerable.Empty<string>())
        {
            try
            {
                foreach (var external in BfresFile.Read(ModelFiles.ReadModel(romfs, Path.GetRelativePath(romfs, texFile), null)).ExternalFiles.Where(e => BntxFile.IsBntx(e.Value.Data.Span)))
                {
                    byte[] data = external.Value.Data.ToArray();
                    foreach (BntxTexture texture in BntxFile.Load(data).Textures) byName.TryAdd(texture.Name, data);
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
        }

        return byName;
    }

    // A texture's file in the game's folders: Tex for BNTX files, and TexToGo, where Tears of the Kingdom keeps the textures a model shares, for TXTG or BNTX files.
    private static string? TextureFile(string romfs, BfShaderSharp.Assets.RomfsFiles files, string name) =>
        files.TextureFile(name) ?? new[] { ".txtg", ".bntx.zs", ".bntx" }.Select(extension => Path.Combine(romfs, "TexToGo", name + extension)).FirstOrDefault(File.Exists);

    // A texture file of a mod: TexToGo for TXTG or BNTX, Tex for BNTX, by the texture's name.
    private static string? ModTextureFile(string mod, string name) =>
        new[] { ("TexToGo", ".txtg"), ("TexToGo", ".bntx.zs"), ("TexToGo", ".bntx"), ("Tex", ".bntx.zs"), ("Tex", ".bntx") }.Select(f => Path.Combine(mod, f.Item1, name + f.Item2)).FirstOrDefault(File.Exists);

    // Reads a model file of the game (decompressed) by its path relative to the romfs, for a material to be copied from.
    private static Func<string, byte[]?> ReadModel(string romfs)
    {
        ZsDicSharp.ZsDic? dictionaries = null;
        return relative =>
        {
            if (!File.Exists(Path.Combine(romfs, relative))) return null;
            // Only a game with zstd files has dictionaries to load.
            if (dictionaries is null && ModelFiles.HasDictionaries(romfs)) dictionaries = ZsDicSharp.ZsDic.FromRomfs(romfs);
            return ModelFiles.ReadModel(romfs, relative, dictionaries);
        };
    }

    public static ModelDocument Read(byte[] bytes, string path, Func<string, byte[]?>? external = null, IReadOnlyDictionary<ulong, string>? names = null, Func<string, byte[]?>? readExample = null)
    {
        ResFile file;
        try { file = BfresFile.Read(bytes); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"{Path.GetFileName(path)} is not a BFRES model file: {e.Message}", e); }
        if (file.Platform == BfresPlatform.WiiU) throw new InvalidDataException("Wii U BFRES files are not supported yet; only the Switch layout is read.");
        List<ModelData> models = [.. file.Models.Select(m => Model(m.Value, names))];
        // Every texture the file carries is decoded so the Textures tab can show it; the albedo of a material that lives in the game's Tex folder is fetched too.
        // Every texture a material names is wanted: the ones the file does not carry come from the game's Tex folder and are listed as shared.
        var wanted = models.SelectMany(m => m.Materials).SelectMany(m => m.Textures).Select(t => t.Texture).Where(t => t.Length > 0 && !t.Equals("dummy", StringComparison.OrdinalIgnoreCase)).ToHashSet();
        foreach (string albedo in models.SelectMany(m => m.Materials).Select(AlbedoPicker.Pick).OfType<string>()) wanted.Add(albedo);
        foreach (var embedded in file.ExternalFiles)
            if (BntxFile.IsBntx(embedded.Value.Data.Span))
                try { foreach (BntxTexture texture in BntxFile.Load(embedded.Value.Data.Span).Textures) wanted.Add(texture.Name); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
        var (infos, images) = TextureLoader.Load(file, wanted, external);
        return new ModelDocument(path, file.Platform.ToString(), file.Version.ToString(), models, infos, images, new BfresEditor(file, readExample, names));
    }

    private static ModelData Model(ResModel model, IReadOnlyDictionary<ulong, string>? names)
    {
        Matrix4x4[] world = WorldMatrices(model.Skeleton);
        var shapes = model.Shapes.Select(s => Shape(model, s.Value, world)).ToList();
        var materials = model.Materials.Select(m => Material(m.Value, names)).ToList();
        return new ModelData(model.Name, shapes, materials, Bones(model.Skeleton, world));
    }

    internal static List<BoneData> Bones(Skeleton skeleton, Matrix4x4[] world) => [.. skeleton.Bones.Values.Select((b, i) => ReadBone(b, world[i].Translation))];

    private static BoneData ReadBone(BfresSharp.Model.Skeleton.Bone bone, Vector3 head)
    {
        Vector4 r = bone.Rotation;
        Vector3 degrees;
        if (bone.FlagsRotation == BoneFlagsRotation.EulerXYZ) degrees = new Vector3(r.X, r.Y, r.Z) * (180f / MathF.PI);
        else
        {
            // A quaternion's equivalent X, Y, Z angles, for reading only.
            Quaternion q = Quaternion.Normalize(new Quaternion(r.X, r.Y, r.Z, r.W));
            float sinP = 2f * (q.W * q.Y - q.Z * q.X);
            degrees = new Vector3(
                MathF.Atan2(2f * (q.W * q.X + q.Y * q.Z), 1f - 2f * (q.X * q.X + q.Y * q.Y)),
                MathF.Abs(sinP) >= 1f ? MathF.CopySign(MathF.PI / 2f, sinP) : MathF.Asin(sinP),
                MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.Y * q.Y + q.Z * q.Z))) * (180f / MathF.PI);
        }

        return new BoneData(bone.Name, bone.ParentIndex, bone.Position, degrees, bone.Scale, head, bone.Visible);
    }

    internal static Matrix4x4[] WorldMatrices(Skeleton skeleton)
    {
        int count = skeleton.Bones.Count;
        var world = new Matrix4x4[count];
        var done = new bool[count];
        for (int i = 0; i < count; i++) World(skeleton, i, world, done, 0);
        return world;
    }

    private const uint SegmentScaleCompensate = 0x800000;

    // Divides the three basis rows of a world matrix by a scale, leaving its translation alone.
    private static Matrix4x4 Descale(Matrix4x4 m, Vector3 scale)
    {
        if (scale == Vector3.One) return m;
        float ix = scale.X != 0f ? 1f / scale.X : 0f, iy = scale.Y != 0f ? 1f / scale.Y : 0f, iz = scale.Z != 0f ? 1f / scale.Z : 0f;
        m.M11 *= ix; m.M12 *= ix; m.M13 *= ix;
        m.M21 *= iy; m.M22 *= iy; m.M23 *= iy;
        m.M31 *= iz; m.M32 *= iz; m.M33 *= iz;
        return m;
    }

    private static Matrix4x4 World(Skeleton skeleton, int index, Matrix4x4[] world, bool[] done, int depth)
    {
        if (done[index]) return world[index];
        Bone bone = skeleton.Bones.Values[index];
        Vector4 r = bone.Rotation;
        // Euler angles are applied about X, then Y, then Z; composing quaternions in that order would apply them the other way round, so the matrices are composed instead, as the game renderer's rest pose does.
        Matrix4x4 rotation = bone.FlagsRotation == BoneFlagsRotation.EulerXYZ
            ? Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y) * Matrix4x4.CreateRotationZ(r.Z)
            : Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new Quaternion(r.X, r.Y, r.Z, r.W)));
        // The skeleton's scaling mode: with none a bone's scale is not part of its pose, and under Maya or Softimage scaling a bone with segment scale compensate divides its parent's own
        // local scale out of the parent's basis before it is placed in it, as the game renders the bind pose.
        int mode = (int)(skeleton.RawFlags >> 8) & 3;
        Matrix4x4 local = mode == 0 ? rotation * Matrix4x4.CreateTranslation(bone.Position) : Matrix4x4.CreateScale(bone.Scale) * rotation * Matrix4x4.CreateTranslation(bone.Position);
        int parent = bone.ParentIndex;
        Matrix4x4 result = local;
        // The depth guard stops a malformed file whose bones name each other as parents.
        if (parent >= 0 && parent < skeleton.Bones.Count && parent != index && depth < skeleton.Bones.Count)
        {
            Matrix4x4 parentWorld = World(skeleton, parent, world, done, depth + 1);
            if (mode >= 2 && (bone.RawFlags & SegmentScaleCompensate) != 0) parentWorld = Descale(parentWorld, skeleton.Bones.Values[parent].Scale);
            result = local * parentWorld;
        }

        world[index] = result;
        done[index] = true;
        return result;
    }

    internal static ShapeData Shape(ResModel model, Shape shape, Matrix4x4[] world)
    {
        if (shape.VertexBufferIndex >= model.VertexBuffers.Count) throw new InvalidDataException($"Shape {shape.Name} uses vertex buffer {shape.VertexBufferIndex} of {model.VertexBuffers.Count}.");
        VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
        int count = (int)buffer.VertexCount;
        var positions = new float[count * 3];
        var normals = new float[count * 3];
        var uvs = new float[count * 2];
        Attribute? second = Find(buffer, "_u1");
        float[]? uvs1 = second is null ? null : new float[count * 2];
        Attribute? position = Find(buffer, "_p0"), normal = Find(buffer, "_n0"), uv = Find(buffer, "_u0"), index = Find(buffer, "_i0");
        Span<uint> words = stackalloc uint[4];
        Matrix4x4 own = shape.BoneIndex < world.Length ? world[shape.BoneIndex] : Matrix4x4.Identity;
        for (int v = 0; v < count; v++)
        {
            if (position is { } p) { p.Read(v, words); Store(positions, v, 3, words); }
            if (normal is { } n) { n.Read(v, words); Store(normals, v, 3, words); }
            if (uv is { } u) { u.Read(v, words); Store(uvs, v, 2, words); }
            if (second is { } u1) { u1.Read(v, words); Store(uvs1!, v, 2, words); }
            if (shape.VertexSkinCount > 1) continue;
            Matrix4x4 matrix = own;
            if (shape.VertexSkinCount == 1)
            {
                // A rigid shape rides one bone of its skin list; a file that gives each vertex an index names it there, otherwise it is the list's first.
                int slot = -1;
                if (index is { } i)
                {
                    i.Read(v, words);
                    slot = (int)words[0];
                }

                matrix = RigidMatrix(model.Skeleton, shape, slot, world) ?? own;
            }

            Vector3 moved = Vector3.Transform(new Vector3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), matrix);
            Vector3 turned = Vector3.TransformNormal(new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), matrix);
            if (turned != Vector3.Zero) turned = Vector3.Normalize(turned);
            (positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]) = (moved.X, moved.Y, moved.Z);
            (normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]) = (turned.X, turned.Y, turned.Z);
        }

        uint[] indices = Indices(shape, count);
        (Vector3 min, Vector3 max) = Bounds(positions, indices);
        return new ShapeData(shape.Name, shape.MaterialIndex, positions, normals, uvs, indices, min, max, [.. buffer.Attributes.Keys], Skin(model, shape, buffer, count, index, Find(buffer, "_w0")), shape.VertexSkinCount, uvs1);
    }

    // Smooth skin names up to four slots of the shape's bone list per vertex with weights; rigid skin one slot; an unskinned shape rides its own bone.
    private static SkinData? Skin(ResModel model, Shape shape, VertexBuffer buffer, int count, Attribute? index, Attribute? weight)
    {
        int bones = model.Skeleton.Bones.Count;
        if (bones == 0) return null;
        int Bone(int slot) => BoneOfVertexIndex(model.Skeleton, shape, slot);

        int influences = Math.Clamp((int)shape.VertexSkinCount, 1, 4);
        int[] indices = new int[count * influences];
        float[] weights = new float[count * influences];
        Span<uint> words = stackalloc uint[4];
        for (int v = 0; v < count; v++)
        {
            if (shape.VertexSkinCount == 0 || index is not { } i)
            {
                // A rigid shape with no per-vertex index rides the first bone of its skin list.
                int ridden = shape.VertexSkinCount == 1 ? FirstBone(model.Skeleton, shape) : -1;
                indices[v * influences] = ridden >= 0 ? ridden : Math.Clamp(shape.BoneIndex, 0, bones - 1);
                weights[v * influences] = 1f;
                continue;
            }

            i.Read(v, words);
            uint[] slots = [words[0], words[1], words[2], words[3]];
            float[] w = [1f, 0f, 0f, 0f];
            if (shape.VertexSkinCount > 1 && weight is { } wa)
            {
                wa.Read(v, words);
                for (int k = 0; k < 4; k++) { float f = BitConverter.UInt32BitsToSingle(words[k]); w[k] = float.IsFinite(f) ? f : 0f; }
            }

            for (int k = 0; k < influences; k++)
            {
                int bone = Bone((int)slots[k]);
                indices[v * influences + k] = Math.Max(bone, 0);
                weights[v * influences + k] = bone < 0 ? 0f : w[k];
            }
        }

        return new SkinData(influences, indices, weights);
    }

    // A rigid vertex names a slot of the shape's bone list; the slot maps to a matrix of the skeleton and that to a bone. A file that stores bone indices directly is read as that.
    private static Matrix4x4? RigidMatrix(Skeleton skeleton, Shape shape, int vertexIndex, Matrix4x4[] world)
    {
        int bone = vertexIndex < 0 ? FirstBone(skeleton, shape) : BoneOfVertexIndex(skeleton, shape, vertexIndex);
        return bone >= 0 && bone < world.Length ? world[bone] : null;
    }

    // A file lists either the bones themselves in a shape's skin list, as the game's newer files do (every entry is a bone that carries a matrix), or matrices of the palette that the skeleton
    // maps to bones.
    private static bool ListsBones(Skeleton skeleton, Shape shape) =>
        shape.SkinBoneIndices.Count > 0 && shape.SkinBoneIndices.All(v => v < skeleton.Bones.Count && (skeleton.Bones.Values[v].SmoothMatrixIndex >= 0 || skeleton.Bones.Values[v].RigidMatrixIndex >= 0));

    // The bone a vertex's blend index names. Where the skin list holds bones the index is a matrix of the palette; otherwise it is a slot of the list, which holds matrices.
    private static int BoneOfVertexIndex(Skeleton skeleton, Shape shape, int index)
    {
        int bones = skeleton.Bones.Count, matrices = skeleton.MatrixToBoneList.Count;
        int bone;
        if (ListsBones(skeleton, shape)) bone = index >= 0 && index < matrices ? skeleton.MatrixToBoneList[index] : -1;
        else if (index < 0 || index >= shape.SkinBoneIndices.Count) bone = -1;
        else
        {
            int matrix = shape.SkinBoneIndices[index];
            bone = matrix < matrices ? skeleton.MatrixToBoneList[matrix] : matrix;
        }

        return bone >= 0 && bone < bones ? bone : -1;
    }

    // The bone a rigid shape rides when its vertices carry no index: the first of its skin list.
    private static int FirstBone(Skeleton skeleton, Shape shape)
    {
        if (shape.SkinBoneIndices.Count == 0) return -1;
        if (ListsBones(skeleton, shape)) return shape.SkinBoneIndices[0];
        return BoneOfVertexIndex(skeleton, shape, 0);
    }

    internal static void Store(float[] target, int vertex, int count, ReadOnlySpan<uint> words)
    {
        for (int c = 0; c < count; c++)
        {
            float value = BitConverter.UInt32BitsToSingle(words[c]);
            target[vertex * count + c] = float.IsFinite(value) ? value : 0f;
        }
    }

    internal static uint[] Indices(Shape shape, int vertexCount)
    {
        if (shape.Meshes.Count == 0 || shape.Meshes[0].PrimitiveType != GX2PrimitiveType.Triangles) return [];
        Mesh mesh = shape.Meshes[0];
        ReadOnlySpan<byte> data = mesh.IndexData.Span;
        int size = mesh.IndexSize, count = data.Length / size / 3 * 3;
        var kept = new List<uint>(count);
        for (int t = 0; t < count; t += 3)
        {
            uint a = Index(data, size, t, mesh.FirstVertex), b = Index(data, size, t + 1, mesh.FirstVertex), c = Index(data, size, t + 2, mesh.FirstVertex);
            // A triangle that names a vertex the buffer lacks would read outside it on the GPU, so the file's broken triangles are dropped.
            if (a < vertexCount && b < vertexCount && c < vertexCount) kept.AddRange([a, b, c]);
        }

        return [.. kept];
    }

    private static uint Index(ReadOnlySpan<byte> data, int size, int i, uint first) => first + size switch
    {
        1 => data[i],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(data[(i * 2)..]),
        _ => BinaryPrimitives.ReadUInt32LittleEndian(data[(i * 4)..]),
    };

    private static (Vector3, Vector3) Bounds(float[] positions, uint[] indices)
    {
        if (indices.Length == 0) return (Vector3.Zero, Vector3.Zero);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (uint i in indices)
        {
            Vector3 p = new(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return (min, max);
    }

    internal static Attribute? Find(VertexBuffer buffer, string name)
    {
        if (!buffer.Attributes.TryGetValue(name, out VertexAttrib? attrib) || attrib.BufferIndex >= buffer.Streams.Count) return null;
        VertexStream stream = buffer.Streams[attrib.BufferIndex];
        try { return new Attribute(VertexFormat.FromWord((uint)attrib.Format), stream.Data, stream.Stride, attrib.Offset); }
        catch (BfShaderSharp.Errors.BfShaderUnsupportedException) { return null; }
    }

    internal readonly record struct Attribute(VertexFormat Format, ReadOnlyMemory<byte> Data, int Stride, int Offset)
    {
        public void Read(int vertex, Span<uint> words)
        {
            int start = vertex * Stride + Offset;
            if (start < 0 || start + Format.ByteSize > Data.Length) { words.Clear(); return; }
            VertexDecoder.Decode(Format, Data.Span[start..], words);
        }
    }

    internal static MaterialData Material(BfresSharp.Model.Material.Material material, IReadOnlyDictionary<ulong, string>? names)
    {
        BfresSharp.Model.Material.ShaderAssign assign = material.ShaderAssign;
        var options = assign.ShaderOptions.Select(o => new KeyValuePair<string, string>(Named(o.Key, names), o.Value)).ToList();
        var textures = new List<MaterialTexture>();
        for (int i = 0; i < material.TextureRefs.Count; i++)
            textures.Add(new MaterialTexture(i < material.Samplers.Count ? Named(material.Samplers.Keys[i], names) : $"#{i}", material.TextureRefs[i]));
        var assigns = assign.SamplerAssigns.Keys.Select(k => new KeyValuePair<string, string>(Named(k, names), Named(assign.SamplerAssigns[k], names))).ToList();
        return new MaterialData(Named(material.Name, names), assign.ShaderArchiveName, assign.ShadingModelName, options, textures, material.ShaderParams.Count, material.RenderInfos.Count, material.Visible, AlphaClipOf(material, names), SamplerAssigns: assigns, Params: ParamsOf(material, names));
    }

    // Only Switch files are read, so the values are little endian.
    private static List<KeyValuePair<string, Vector4>> ParamsOf(BfresSharp.Model.Material.Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. material.ShaderParams.Values.Where(p => p.Type is BfresSharp.Model.Material.ShaderParamType.Float or BfresSharp.Model.Material.ShaderParamType.Float4)
            .Select(p => new KeyValuePair<string, Vector4>(Named(p.Name, names), Padded(BfresSharp.Model.Material.ShaderParamValues.ReadFloats(material, p, bigEndian: false))))];

    private static Vector4 Padded(float[] values) => values is [var x, var y, var z, var w] ? new Vector4(x, y, z, w) : new Vector4(values[0], 0, 0, 0);

    // The material's alpha test from its render info (gsys_alpha_test_enable, _func and _value), or null when it has none turned on.
    private static AlphaClip? AlphaClipOf(BfresSharp.Model.Material.Material material, IReadOnlyDictionary<ulong, string>? names)
    {
        string? enable = null, function = null;
        float reference = 0.5f;
        for (int i = 0; i < material.RenderInfos.Count; i++)
        {
            BfresSharp.Model.Material.RenderInfo info = material.RenderInfos.Values[i];
            switch (Named(info.Name, names))
            {
                case "gsys_alpha_test_enable": enable = info.Strings.FirstOrDefault(); break;
                case "gsys_alpha_test_func": function = info.Strings.FirstOrDefault(); break;
                case "gsys_alpha_test_value" when info.Floats.Length > 0: reference = info.Floats[0]; break;
            }
        }

        return enable == "true" ? new AlphaClip(function ?? "gequal", reference) : null;
    }

    /// <summary>A name the file stores as a hash (0x and sixteen hex digits) shown by its name from the game's ExternalBinaryString table; any other name, or a hash the table lacks, is returned as it is.</summary>
    public static string Named(string name, IReadOnlyDictionary<ulong, string>? names) =>
        names is not null && name is { Length: 18 } && name.StartsWith("0x", StringComparison.Ordinal)
        && ulong.TryParse(name.AsSpan(2), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out ulong hash)
        && names.TryGetValue(hash, out string? known) ? known : name;
}
