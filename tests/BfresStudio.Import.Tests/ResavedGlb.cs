using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace BfresStudio.Import.Tests;

// A GLB as a tool that works at a rate of its own saves it again: every channel of its animations keyed that many times a second, from what it held there.
internal static class ResavedGlb
{
    public static byte[] At(byte[] glb, float rate)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        JsonNode json = JsonNode.Parse(Encoding.UTF8.GetString(glb, 20, length))!;
        List<byte> data = [.. glb.AsSpan(28 + length).ToArray()];
        JsonArray accessors = json["accessors"]!.AsArray(), views = json["bufferViews"]!.AsArray();
        float[] Read(int index)
        {
            JsonNode accessor = accessors[index]!, view = views[(int)accessor["bufferView"]!]!;
            int width = (string)accessor["type"]! switch { "VEC3" => 3, "VEC4" => 4, _ => 1 };
            int from = 28 + length + ((int?)view["byteOffset"] ?? 0) + ((int?)accessor["byteOffset"] ?? 0);
            return [.. Enumerable.Range(0, (int)accessor["count"]! * width).Select(i => BinaryPrimitives.ReadSingleLittleEndian(glb.AsSpan(from + i * 4)))];
        }

        int Add(float[] values, int width)
        {
            views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = data.Count, ["byteLength"] = values.Length * 4 });
            foreach (float value in values) data.AddRange(BitConverter.GetBytes(value));
            JsonObject accessor = new() { ["bufferView"] = views.Count - 1, ["componentType"] = 5126, ["count"] = values.Length / width, ["type"] = width == 1 ? "SCALAR" : $"VEC{width}" };
            if (width == 1) (accessor["min"], accessor["max"]) = (new JsonArray(values.Min()), new JsonArray(values.Max()));
            accessors.Add(accessor);
            return accessors.Count - 1;
        }

        foreach (JsonNode? animation in json["animations"]!.AsArray())
            foreach (JsonNode? channel in animation!["channels"]!.AsArray())
            {
                JsonNode sampler = animation["samplers"]![(int)channel!["sampler"]!]!;
                string path = (string)channel["target"]!["path"]!;
                float[] times = Read((int)sampler["input"]!), values = Read((int)sampler["output"]!);
                int width = values.Length / times.Length;
                float[] moments = [.. Enumerable.Range(0, (int)MathF.Floor(times[^1] * rate + 1e-3f) + 1).Select(k => k / rate)];
                float[] held = [.. moments.SelectMany(t => Value(times, values, width, t, (string?)sampler["interpolation"] == "STEP", path == "rotation"))];
                (sampler["input"], sampler["output"]) = (Add(moments, 1), Add(held, path == "weights" ? 1 : width));
            }

        json["buffers"]![0]!["byteLength"] = data.Count;
        return Packed(json.ToJsonString(), data);
    }

    private static IEnumerable<float> Value(float[] times, float[] values, int width, float time, bool stepped, bool rotation)
    {
        int before = Math.Max(Array.FindLastIndex(times, t => t <= time + 1e-5f), 0), after = Math.Min(before + 1, times.Length - 1);
        float part = stepped || after == before ? 0f : Math.Clamp((time - times[before]) / (times[after] - times[before]), 0f, 1f);
        float[] value = [.. Enumerable.Range(0, width).Select(c => float.Lerp(values[before * width + c], values[after * width + c], part))];
        if (!rotation) return value;
        Vector4 turn = Vector4.Normalize(new Vector4(value[0], value[1], value[2], value[3]));
        return [turn.X, turn.Y, turn.Z, turn.W];
    }

    private static byte[] Packed(string json, List<byte> data)
    {
        byte[] text = Encoding.UTF8.GetBytes(json.PadRight((Encoding.UTF8.GetByteCount(json) + 3) / 4 * 4));
        while (data.Count % 4 != 0) data.Add(0);
        MemoryStream file = new();
        using BinaryWriter into = new(file);
        foreach (int word in new[] { 0x46546C67, 2, 28 + text.Length + data.Count, text.Length, 0x4E4F534A }) into.Write(word);
        into.Write(text);
        into.Write(data.Count);
        into.Write(0x004E4942);
        into.Write(data.ToArray());
        into.Flush();
        return file.ToArray();
    }
}
