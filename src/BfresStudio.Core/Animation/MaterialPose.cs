using System.Numerics;

namespace BfresStudio;

/// <summary>What a material clip makes of a document's materials at a moment.</summary>
/// <remarks>
/// A curve drives a number of a parameter the material holds: of a texture matrix the mode, scale, turn or shift at its byte, and of any other the component at its byte. A pattern puts another texture on
/// a sampler where there is a picture of it. A material is given as a new <see cref="MaterialData"/>, the document's own staying as it is, along with the word each curve gives.
/// </remarks>
internal static class MaterialPose
{
    // Lays the clip over the materials gathered so far, adding those it is the first to change.
    public static void Gather(ModelDocument document, MaterialClip clip, float frame, Dictionary<MaterialSelection, MaterialData> into, List<ParamWrite> writes)
    {
        bool AtHand(string texture) => clip.Images.Any(i => i.Name == texture) || document.Images?.Any(i => i.Name == texture) == true;

        Dictionary<string, MaterialTrack> tracks = new(StringComparer.Ordinal);
        foreach (MaterialTrack track in clip.Tracks) tracks.TryAdd(track.Material, track);
        for (int m = 0; m < document.Models.Count; m++)
            for (int i = 0; i < document.Models[m].Materials.Count; i++)
            {
                if (!tracks.TryGetValue(document.Models[m].Materials[i].Name, out MaterialTrack? track)) continue;
                MaterialSelection at = new(m, i);
                MaterialData material = into.GetValueOrDefault(at) ?? document.Models[m].Materials[i];
                if (track.Params.Count > 0) material = Params(material, track.Params, frame);
                writes.AddRange(track.Params.SelectMany(p => p.Curves.Select(c => new ParamWrite(at, p.Param, c.Offset, Word(c, frame)))));
                if (track.Patterns.Count > 0) material = Patterns(material, track.Patterns, clip.Textures, AtHand, frame);
                if (track.Visibility is { } visibility) material = material with { Visible = visibility.IsOn(frame) };
                into[at] = material;
            }
    }

    private static uint Word(ParamCurve curve, float frame) =>
        curve.Integer ? unchecked((uint)(int)curve.Curve.At(frame)) : BitConverter.SingleToUInt32Bits(curve.Curve.At(frame));

    private static MaterialData Params(MaterialData material, IReadOnlyList<ParamTrack> tracks, float frame)
    {
        if (material.Params is null) return material;
        List<KeyValuePair<string, Vector4>> values = [.. material.Params];
        List<KeyValuePair<string, float>> turns = [.. material.Turns ?? []];
        List<KeyValuePair<string, int>> modes = [.. material.Modes ?? []];
        foreach (ParamTrack track in tracks)
        {
            int at = values.FindIndex(p => p.Key == track.Param);
            if (at < 0) continue;
            // Only a texture matrix has a turn listed.
            int turn = turns.FindIndex(t => t.Key == track.Param);
            if (turn < 0) values[at] = new(track.Param, Vector(values[at].Value, track, frame));
            else
            {
                Vector4 value = values[at].Value;
                foreach (ParamCurve curve in track.Curves)
                {
                    float now = curve.Curve.At(frame);
                    switch (curve.Offset)
                    {
                        case 0: Set(modes, track.Param, (int)now); break;
                        case 4: value.X = now; break;
                        case 8: value.Y = now; break;
                        case 12: turns[turn] = new(track.Param, now); break;
                        case 16: value.Z = now; break;
                        case 20: value.W = now; break;
                    }
                }

                values[at] = new(track.Param, value);
            }
        }

        return material with { Params = values, Turns = turns, Modes = modes };
    }

    private static Vector4 Vector(Vector4 value, ParamTrack track, float frame)
    {
        foreach (ParamCurve curve in track.Curves)
        {
            float now = curve.Curve.At(frame);
            switch (curve.Offset)
            {
                case 0: value.X = now; break;
                case 4: value.Y = now; break;
                case 8: value.Z = now; break;
                case 12: value.W = now; break;
            }
        }

        return value;
    }

    private static void Set(List<KeyValuePair<string, int>> list, string name, int value)
    {
        int at = list.FindIndex(p => p.Key == name);
        if (at < 0) list.Add(new(name, value));
        else list[at] = new(name, value);
    }

    private static MaterialData Patterns(MaterialData material, IReadOnlyList<PatternTrack> tracks, IReadOnlyList<string> names, Func<string, bool> atHand, float frame)
    {
        List<MaterialTexture> textures = [.. material.Textures];
        foreach (PatternTrack track in tracks)
        {
            int slot = textures.FindIndex(t => t.Sampler == track.Sampler), index = (int)MathF.Round(track.Texture.At(frame));
            if (slot >= 0 && (uint)index < (uint)names.Count && atHand(names[index])) textures[slot] = textures[slot] with { Texture = names[index] };
        }

        return material with { Textures = textures };
    }
}
