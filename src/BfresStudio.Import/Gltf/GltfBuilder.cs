using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Collects the binary data of a glTF file being written, with the views and accessors that describe it, and packs the whole into a GLB.</summary>
/// <remarks>Everything goes into one buffer, each piece starting on a boundary of four bytes. A method that adds data returns the accessor's (or view's) index.</remarks>
internal sealed class GltfBuilder
{
    public const int VertexData = 34962, IndexData = 34963;
    private const int Single = 5126, UnsignedShort = 5123, UnsignedInt = 5125;

    private readonly MemoryStream _data = new();
    private readonly JsonArray _views = [], _accessors = [];

    // A view of bytes as they are, such as a picture.
    public int View(ReadOnlySpan<byte> bytes, int? target = null)
    {
        while (_data.Length % 4 != 0) _data.WriteByte(0);
        JsonObject view = new() { ["buffer"] = 0, ["byteOffset"] = _data.Length, ["byteLength"] = bytes.Length };
        if (target is { } t) view["target"] = t;
        _data.Write(bytes);
        _views.Add(view);
        return _views.Count - 1;
    }

    // Floats, as many a thing as its type holds. With bounds the smallest and largest of each are stated, which positions and times must have.
    public int Floats(ReadOnlySpan<float> values, string type, bool bounds = false, int? target = null)
    {
        int width = Width(type);
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), float.IsFinite(values[i]) ? values[i] : 0f);
        JsonObject accessor = Accessor(View(bytes, target), Single, values.Length / width, type);
        if (bounds && values.Length >= width)
        {
            float[] min = values[..width].ToArray(), max = values[..width].ToArray();
            for (int i = width; i < values.Length; i++) (min[i % width], max[i % width]) = (MathF.Min(min[i % width], values[i]), MathF.Max(max[i % width], values[i]));
            accessor["min"] = new JsonArray([.. min.Select(v => (JsonNode)v)]);
            accessor["max"] = new JsonArray([.. max.Select(v => (JsonNode)v)]);
        }

        return _accessors.Count - 1;
    }

    public int Matrices(IReadOnlyList<Matrix4x4> matrices)
    {
        // A row-vector matrix written row by row is the column-vector matrix glTF wants written column by column.
        float[] values = new float[matrices.Count * 16];
        for (int m = 0; m < matrices.Count; m++)
            for (int i = 0; i < 16; i++) values[m * 16 + i] = matrices[m][i / 4, i % 4];
        return Floats(values, "MAT4");
    }

    public int Indices(ReadOnlySpan<uint> values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        Accessor(View(bytes, IndexData), UnsignedInt, values.Length, "SCALAR");
        return _accessors.Count - 1;
    }

    // Four joint numbers a vertex.
    public int Joints(ReadOnlySpan<ushort> values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        Accessor(View(bytes, VertexData), UnsignedShort, values.Length / 4, "VEC4");
        return _accessors.Count - 1;
    }

    // The finished file: the description, then the data, as the two chunks of a GLB. The description is given its buffers, views and accessors here.
    public byte[] Glb(JsonObject root)
    {
        while (_data.Length % 4 != 0) _data.WriteByte(0);
        if (_data.Length > 0) root["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = _data.Length });
        if (_views.Count > 0) root["bufferViews"] = _views;
        if (_accessors.Count > 0) root["accessors"] = _accessors;
        byte[] text = Encoding.UTF8.GetBytes(root.ToJsonString());
        int padded = (text.Length + 3) & ~3, binary = (int)_data.Length;
        byte[] file = new byte[12 + 8 + padded + (binary > 0 ? 8 + binary : 0)];
        Span<byte> at = file;
        "glTF"u8.CopyTo(at);
        BinaryPrimitives.WriteUInt32LittleEndian(at[4..], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(at[8..], (uint)file.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(at[12..], (uint)padded);
        "JSON"u8.CopyTo(at[16..]);
        text.CopyTo(at[20..]);
        at[(20 + text.Length)..(20 + padded)].Fill((byte)' ');
        if (binary == 0) return file;
        BinaryPrimitives.WriteUInt32LittleEndian(at[(20 + padded)..], (uint)binary);
        "BIN\0"u8.CopyTo(at[(24 + padded)..]);
        _data.ToArray().CopyTo(at[(28 + padded)..]);
        return file;
    }

    private JsonObject Accessor(int view, int component, int count, string type)
    {
        JsonObject accessor = new() { ["bufferView"] = view, ["componentType"] = component, ["count"] = count, ["type"] = type };
        _accessors.Add(accessor);
        return accessor;
    }

    public static int Width(string type) => type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" or "MAT2" => 4, "MAT3" => 9, "MAT4" => 16, _ => throw new InvalidDataException($"Unknown glTF type {type}.") };
}
