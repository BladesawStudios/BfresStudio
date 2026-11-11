using System.IO.Compression;
using System.Text;

namespace BfresStudio.Fbx;

/// <summary>Reads the binary form of an FBX file into a tree of records.</summary>
/// <remarks>
/// The file is a header, a version, and records one after another. A record says where it ends, how many values it has and how long they are, then its name, its values
/// and the records inside it. From version 7.5 those three numbers are 64-bit. An array is a count, an encoding (raw or zlib) and its byte length. A record of nothing but zeros ends a list.
/// </remarks>
internal static class FbxBinaryReader
{
    private const string Magic = "Kaydara FBX Binary  \0";

    public static bool IsBinary(ReadOnlySpan<byte> file) => file.Length > 23 && Encoding.ASCII.GetString(file[..Magic.Length]) == Magic;

    public static FbxNode Read(byte[] file, out int version)
    {
        using MemoryStream stream = new(file, writable: false);
        using BinaryReader reader = new(stream, Encoding.UTF8);
        stream.Position = Magic.Length + 2;
        version = reader.ReadInt32();
        bool wide = version >= 7500;

        FbxNode root = new("");
        while (stream.Position < file.Length)
        {
            if (ReadRecord(reader, wide) is not { } node) break;
            root.Children.Add(node);
        }
        return root;
    }

    // A record, or null for the empty one that ends a list.
    private static FbxNode? ReadRecord(BinaryReader reader, bool wide)
    {
        long end = wide ? (long)reader.ReadUInt64() : reader.ReadUInt32();
        long count = wide ? (long)reader.ReadUInt64() : reader.ReadUInt32();
        long listLength = wide ? (long)reader.ReadUInt64() : reader.ReadUInt32();
        byte nameLength = reader.ReadByte();
        if (end == 0) return null;

        FbxNode node = new(Encoding.UTF8.GetString(reader.ReadBytes(nameLength)));
        for (long i = 0; i < count; i++) node.Values.Add(ReadValue(reader));

        Stream stream = reader.BaseStream;
        while (stream.Position < end)
        {
            if (ReadRecord(reader, wide) is not { } child) break;
            node.Children.Add(child);
        }
        stream.Position = end;
        return node;
    }

    private static object ReadValue(BinaryReader reader)
    {
        char type = (char)reader.ReadByte();
        switch (type)
        {
            case 'Y': return reader.ReadInt16();
            case 'C': return reader.ReadByte() != 0;
            case 'I': return reader.ReadInt32();
            case 'F': return reader.ReadSingle();
            case 'D': return reader.ReadDouble();
            case 'L': return reader.ReadInt64();
            case 'S': return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            case 'R': return reader.ReadBytes(reader.ReadInt32());
            case 'f' or 'd' or 'l' or 'i' or 'b': return ReadArray(reader, type);
            default: throw new InvalidDataException($"FBX value type '{type}' is not known");
        }
    }

    private static object ReadArray(BinaryReader reader, char type)
    {
        int count = reader.ReadInt32();
        int encoding = reader.ReadInt32();
        int length = reader.ReadInt32();
        byte[] raw = reader.ReadBytes(length);
        if (encoding == 1)
        {
            using ZLibStream zlib = new(new MemoryStream(raw), CompressionMode.Decompress);
            using MemoryStream inflated = new();
            zlib.CopyTo(inflated);
            raw = inflated.ToArray();
        }

        ReadOnlySpan<byte> bytes = raw;
        switch (type)
        {
            case 'f': return Convert<float>(bytes, count, 4);
            case 'd': return Convert<double>(bytes, count, 8);
            case 'l': return Convert<long>(bytes, count, 8);
            case 'i': return Convert<int>(bytes, count, 4);
            default:
                bool[] flags = new bool[count];
                for (int i = 0; i < count; i++) flags[i] = bytes[i] != 0;
                return flags;
        }
    }

    private static T[] Convert<T>(ReadOnlySpan<byte> bytes, int count, int size) where T : unmanaged
    {
        if (bytes.Length < count * size) throw new InvalidDataException("An FBX array is shorter than it says");
        T[] result = new T[count];
        bytes[..(count * size)].CopyTo(System.Runtime.InteropServices.MemoryMarshal.AsBytes(result.AsSpan()));
        return result;
    }
}
