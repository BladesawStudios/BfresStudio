using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>An opened glTF 2.0 file, as a GLB or as a text file with its data beside or inside it, and the numbers its accessors give.</summary>
/// <remarks>
/// Only what the studio's readers need is offered: the description as it is written, the bytes of a view, and accessors as floats, whole numbers spread over -1 to 1 or 0 to 1 where the accessor says
/// to, sparse ones filled in. A file that is not glTF 2.0, or points outside its data, raises <see cref="InvalidDataException"/>.
/// </remarks>
internal sealed class GltfFile
{
    private readonly string? _folder;
    private readonly byte[]? _binary;
    private readonly Dictionary<int, byte[]> _buffers = [];

    private GltfFile(JsonObject root, byte[]? binary, string? folder) => (Root, _binary, _folder) = (root, binary, folder);

    public JsonObject Root { get; }

    // folder is where files the description names are looked for.
    public static GltfFile Read(byte[] bytes, string? folder)
    {
        ReadOnlySpan<byte> text = bytes;
        byte[]? binary = null;
        if (bytes.Length >= 20 && text.StartsWith("glTF"u8))
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(text[4..]) != 2) throw new InvalidDataException("Only glTF 2.0 files can be read.");
            int length = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(text[12..]), (uint)(bytes.Length - 20));
            if (bytes.Length >= 28 + length) binary = bytes[(28 + length)..(28 + length + (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(text[(20 + length)..]), (uint)(bytes.Length - 28 - length)))];
            text = text.Slice(20, length);
        }

        if (text.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) text = text[3..];
        JsonObject? root;
        try { root = JsonNode.Parse(text) as JsonObject; }
        catch (JsonException e) { throw new InvalidDataException($"This is not a glTF file: {e.Message}", e); }
        if (root?["asset"]?["version"]?.GetValue<string>().StartsWith('2') != true) throw new InvalidDataException("This is not a glTF 2.0 file.");
        return new GltfFile(root, binary, folder);
    }

    public JsonArray List(string name) => Root[name] as JsonArray ?? [];

    // An accessor's numbers, every thing's after the one before.
    public float[] Floats(int accessor)
    {
        JsonObject a = Item("accessors", accessor);
        int width = GltfBuilder.Width(a["type"]!.GetValue<string>()), count = Number(a, "count"), component = Number(a, "componentType");
        long total = (long)count * width;
        if (count < 0 || total > 50_000_000) throw new InvalidDataException("An accessor of the file is too large.");
        float[] values = new float[total];
        bool normalized = a["normalized"]?.GetValue<bool>() == true;
        if (a["bufferView"] is not null) Fill(values, width, component, normalized, Number(a, "bufferView"), Number(a, "byteOffset"));
        if (a["sparse"] is JsonObject sparse) Sparse(values, width, component, normalized, sparse);
        return values;
    }

    // The bytes of a view, such as a picture the file holds.
    public byte[] Bytes(int view) => View(view).ToArray();

    private void Fill(float[] into, int width, int component, bool normalized, int view, int offset)
    {
        JsonObject v = Item("bufferViews", view);
        int size = Size(component), stride = Number(v, "byteStride") is > 0 and var s ? s : width * size;
        ReadOnlySpan<byte> data = View(view);
        for (int i = 0; i < into.Length / width; i++)
            for (int c = 0; c < width; c++)
            {
                long at = offset + (long)i * stride + c * size;
                if (at < 0 || at + size > data.Length) throw new InvalidDataException("An accessor of the file reads past its data.");
                into[i * width + c] = Component(data[(int)at..], component, normalized);
            }
    }

    // The things a sparse accessor changes: which they are, and what each of them holds.
    private void Sparse(float[] into, int width, int component, bool normalized, JsonObject sparse)
    {
        int count = Number(sparse, "count");
        JsonObject indices = sparse["indices"]!.AsObject(), values = sparse["values"]!.AsObject();
        float[] changed = new float[count * width];
        Fill(changed, width, component, normalized, Number(values, "bufferView"), Number(values, "byteOffset"));
        ReadOnlySpan<byte> which = View(Number(indices, "bufferView"))[Number(indices, "byteOffset")..];
        int kind = Number(indices, "componentType"), size = Size(kind);
        for (int i = 0; i < count; i++)
        {
            long at = (long)Component(which[(i * size)..], kind, false) * width;
            if (at < 0 || at + width > into.Length) throw new InvalidDataException("A sparse accessor of the file changes what is not there.");
            changed.AsSpan(i * width, width).CopyTo(into.AsSpan((int)at));
        }
    }

    private ReadOnlySpan<byte> View(int index)
    {
        JsonObject view = Item("bufferViews", index);
        byte[] buffer = Buffer(Number(view, "buffer"));
        int offset = Number(view, "byteOffset"), length = Number(view, "byteLength");
        if (offset < 0 || length < 0 || (long)offset + length > buffer.Length) throw new InvalidDataException("A buffer view of the file reaches past its buffer.");
        return buffer.AsSpan(offset, length);
    }

    private byte[] Buffer(int index)
    {
        if (_buffers.TryGetValue(index, out byte[]? held)) return held;
        string? uri = Item("buffers", index)["uri"]?.GetValue<string>();
        if (uri is null) return _binary ?? throw new InvalidDataException("The file's data is missing.");
        if (uri.StartsWith("data:", StringComparison.Ordinal))
        {
            try { return _buffers[index] = Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]); }
            catch (FormatException e) { throw new InvalidDataException("The data inside the file cannot be unpacked.", e); }
        }

        // A data file is only looked for beside the file that names it.
        string name = Uri.UnescapeDataString(uri);
        string path = _folder is null ? "" : Path.GetFullPath(Path.Combine(_folder, name));
        if (_folder is null || !path.StartsWith(Path.GetFullPath(_folder), StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new InvalidDataException($"The data file \"{name}\" is not beside the glTF file.");
        return _buffers[index] = File.ReadAllBytes(path);
    }

    private JsonObject Item(string list, int index) =>
        (uint)index < (uint)List(list).Count && List(list)[index] is JsonObject item ? item : throw new InvalidDataException($"The file names an entry of {list} it does not have.");

    private static int Number(JsonObject from, string name) => from[name]?.GetValue<int>() ?? 0;

    private static int Size(int component) => component switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw new InvalidDataException($"Unknown component type {component}.") };

    private static float Component(ReadOnlySpan<byte> at, int component, bool normalized) => component switch
    {
        5120 => normalized ? MathF.Max((sbyte)at[0] / 127f, -1f) : (sbyte)at[0],
        5121 => normalized ? at[0] / 255f : at[0],
        5122 => normalized ? MathF.Max(BinaryPrimitives.ReadInt16LittleEndian(at) / 32767f, -1f) : BinaryPrimitives.ReadInt16LittleEndian(at),
        5123 => normalized ? BinaryPrimitives.ReadUInt16LittleEndian(at) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(at),
        5125 => BinaryPrimitives.ReadUInt32LittleEndian(at),
        _ => BinaryPrimitives.ReadSingleLittleEndian(at),
    };
}
