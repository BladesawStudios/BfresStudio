using System.Numerics;

namespace BfresStudio.UI;

/// <summary>What the Add Material window says above its button about the picked material going where it is meant to.</summary>
/// <remarks>
/// A replacement asks first, then says what becomes of the textures the old material had (see <see cref="TexturePort"/>). After that comes only what needs saying about the objects: why one cannot take the
/// material, and the vertex data they would gain.
/// </remarks>
public static class PlacementNotes
{
    private const int MostNamed = 6;

    public static IEnumerable<(string Text, Vector4 Color)> For(ModelData model, MaterialPlacement placement, MaterialKind kind, IReadOnlyList<string> samplers) =>
        placement.Replaces ? Replacing(model.Materials[placement.Replaced], placement, samplers).Concat(Objects(placement, kind)) : Objects(placement, kind);

    private static IEnumerable<(string Text, Vector4 Color)> Replacing(MaterialData old, MaterialPlacement placement, IReadOnlyList<string> samplers)
    {
        string users = placement.Shapes.Count switch { 0 => "No object uses it.", 1 => $"{placement.Shapes[0].Name} will use the new one.", int n => $"{n} objects will use the new one." };
        yield return ($"Do you want to replace {old.Name}? {users}", Theme.TextBright);
        TexturePort port = TexturePort.Plan(old.Textures, samplers);
        string[] unfilled = [.. samplers.Where((_, i) => port.Textures[i] is null)];
        if (port.Dropped.Count > 0) yield return ($"No place for your textures on {Listed([.. port.Dropped.Select(t => t.Sampler)])}.", Theme.Bad);
        if (unfilled.Length > 0) yield return ($"New textures on {Listed(unfilled)}.", Theme.TextDim);
        if (port.Dropped.Count == 0 && unfilled.Length == 0) yield return ("Your textures carry over.", Theme.TextDim);
    }

    private static IEnumerable<(string Text, Vector4 Color)> Objects(MaterialPlacement placement, MaterialKind kind)
    {
        bool one = placement.Shapes.Count == 1;
        int[] unfit = [.. (placement.SkinCounts ?? []).Where(skin => SkinFit.Target(kind.SkinCounts.Keys, skin) is null)];
        if (unfit.Length > 0)
            yield return (kind.SkinCounts.Count == 0 ? "The game uses this material on no object." : $"{(one ? "The object has" : "Objects here have")} {Joined(unfit, "and")} {(unfit is [1] ? "bone" : "bones")} per vertex; this material needs {Joined([.. kind.SkinCounts.Keys.Order()], "or")}.", Theme.Bad);
        if (placement.Attributes is not { } have) yield break;
        string[] lacking = [.. kind.Attributes.Where(a => !have.Contains(a) && !VertexAttributes.IsSkin(a) && !VertexAttributes.CanMake(a))];
        if (lacking.Length > 0) yield return ($"{(one ? "The object lacks" : "Not every object has")} {string.Join(", ", lacking)}.", Theme.Bad);
        string[] added = [.. VertexAttributes.Missing(kind.Attributes, have)];
        if (added.Length > 0) yield return ($"Adds {string.Join(", ", added)} to {(one ? "the object" : $"the objects that lack {(added.Length == 1 ? "it" : "them")}")}.", Theme.TextDim);
    }

    // 0, 3 or 4.
    private static string Joined(int[] counts, string last) =>
        counts.Length < 2 ? string.Join("", counts) : $"{string.Join(", ", counts[..^1])} {last} {counts[^1]}";

    private static string Listed(IReadOnlyList<string> names) =>
        names.Count <= MostNamed ? string.Join(", ", names) : $"{string.Join(", ", names.Take(MostNamed))} and {names.Count - MostNamed} more";
}
