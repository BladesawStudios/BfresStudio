using System.Text;
using BfresStudio;

namespace TextureRules;

/// <summary>One texture of a dump, with what the rules may look at: its name and its size.</summary>
internal sealed record Sample(string Name, int Width, int Height, StoredFormat Target, string Swizzle, PictureTraits? Measured = null)
{
    public PictureTraits Picture => Measured ?? default;

    public string Role { get; } = TextureName.Role(Name);

    public string Prefix { get; } = TextureName.Prefix(Name);

    public int Side => Math.Max(Width, Height);
}

/// <summary>Learns, per texture role, a small decision tree over the prefix of the name and the size that reproduces the formats the game chose, and writes it as C#.</summary>
/// <remarks>
/// Besides the name and the size, a split may ask what the picture is like (its alpha, greyness, detail, contrast and colour, measured as the studio measures a picture it is given), because the Switch 2 game's tool picks its
/// formats from the picture too. A split is kept only when it makes at least <see cref="MinGain"/> more of the textures come out right and leaves at least <see cref="MinLeaf"/> in each branch, so the rules stay few and do not memorise names.
/// What the tree cannot explain is not in the name or the size; it is the game's tool choosing a bit rate from the picture.
/// </remarks>
internal static class Learner
{
    private const int MinLeaf = 12, MinGain = 12, MaxDepth = 4;

    internal abstract record Node;

    internal sealed record Leaf(StoredFormat Target) : Node;

    internal sealed record Split(string Test, string Value, Node Yes, Node No) : Node;

    // Whether a split may ask about the picture; the rules used for a picture that was not measured are learnt without.
    private static bool _picture = true;

    public static Dictionary<string, Node> Learn(IReadOnlyList<Sample> samples) =>
        samples.GroupBy(s => s.Role).Where(g => g.Count() >= MinLeaf).ToDictionary(g => g.Key, g => Grow([.. g], 0));

    public static T WithoutPicture<T>(Func<T> learn)
    {
        _picture = false;
        try { return learn(); }
        finally { _picture = true; }
    }

    public static StoredFormat Majority(IReadOnlyList<Sample> samples) =>
        samples.GroupBy(s => s.Target).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.ToString(), StringComparer.Ordinal).First().Key;

    public static StoredFormat Predict(Node node, Sample s) => node switch
    {
        Leaf l => l.Target,
        Split p => Predict(Holds(p.Test, p.Value, s) ? p.Yes : p.No, s),
        _ => throw new InvalidOperationException(),
    };

    public static bool Holds(string test, string value, Sample s) => test switch
    {
        "prefix" => s.Prefix == value,
        "side" => s.Side <= int.Parse(value),
        "square" => s.Width == s.Height,
        "alpha" => s.Picture.HasAlpha,
        "grey" => s.Picture.IsGrey,
        "normal" => s.Picture.LooksLikeNormalMap,
        "detail" => s.Picture.Detail <= int.Parse(value),
        "contrast" => s.Picture.Contrast <= int.Parse(value),
        "colour" => s.Picture.Colour <= int.Parse(value),
        "clear" => s.Picture.Clear <= int.Parse(value),
        "coarse" => s.Picture.Coarse <= int.Parse(value),
        "flat" => s.Picture.Flat <= int.Parse(value),
        _ => throw new InvalidOperationException(test),
    };

    private static int Correct(IReadOnlyList<Sample> samples) => samples.Count == 0 ? 0 : samples.GroupBy(s => s.Target).Max(g => g.Count());

    private static Node Grow(List<Sample> samples, int depth)
    {
        Leaf leaf = new(Majority(samples));
        if (depth >= MaxDepth || Correct(samples) == samples.Count) return leaf;
        int baseline = Correct(samples);
        (string Test, string Value)? best = null;
        int bestScore = baseline + MinGain - 1;
        foreach ((string test, string value) in Candidates(samples))
        {
            List<Sample> yes = [.. samples.Where(s => Holds(test, value, s))], no = [.. samples.Where(s => !Holds(test, value, s))];
            if (yes.Count < MinLeaf || no.Count < MinLeaf) continue;
            int score = Correct(yes) + Correct(no);
            if (score > bestScore) (best, bestScore) = ((test, value), score);
        }

        if (best is not { } chosen) return leaf;
        return new Split(chosen.Test, chosen.Value, Grow([.. samples.Where(s => Holds(chosen.Test, chosen.Value, s))], depth + 1), Grow([.. samples.Where(s => !Holds(chosen.Test, chosen.Value, s))], depth + 1));
    }

    private static IEnumerable<(string, string)> Candidates(List<Sample> samples)
    {
        foreach (string prefix in samples.GroupBy(s => s.Prefix).OrderByDescending(g => g.Count()).Take(24).Select(g => g.Key)) yield return ("prefix", prefix);
        foreach (int side in samples.Select(s => s.Side).Distinct().Order()) yield return ("side", side.ToString());
        yield return ("square", "");
        if (!_picture || samples.All(s => s.Measured is null)) yield break;
        yield return ("alpha", "");
        yield return ("grey", "");
        yield return ("normal", "");
        foreach ((string test, Func<Sample, int> pick) in new (string, Func<Sample, int>)[] { ("detail", s => s.Picture.Detail), ("contrast", s => s.Picture.Contrast), ("colour", s => s.Picture.Colour), ("clear", s => s.Picture.Clear), ("coarse", s => s.Picture.Coarse), ("flat", s => s.Picture.Flat) })
        {
            int[] values = [.. samples.Select(pick).Order()];
            foreach (int cut in Enumerable.Range(1, 19).Select(i => values[values.Length * i / 20]).Distinct()) yield return (test, cut.ToString());
        }
    }

    /// <summary>The fraction of <paramref name="test"/> the rules learnt from <paramref name="train"/> get right, falling back to the game-wide majority for a role with no tree.</summary>
    public static double Accuracy(IReadOnlyList<Sample> train, IReadOnlyList<Sample> test)
    {
        Dictionary<string, Node> trees = Learn(train);
        StoredFormat fallback = Majority(train);
        return test.Count(s => (trees.TryGetValue(s.Role, out Node? t) ? Predict(t, s) : fallback) == s.Target) / (double)test.Count;
    }

    /// <summary>The fraction right with the role alone, to show what the splits add.</summary>
    public static double RoleOnlyAccuracy(IReadOnlyList<Sample> train, IReadOnlyList<Sample> test)
    {
        Dictionary<string, StoredFormat> byRole = train.GroupBy(s => s.Role).ToDictionary(g => g.Key, g => Majority([.. g]));
        StoredFormat fallback = Majority(train);
        return test.Count(s => byRole.GetValueOrDefault(s.Role, fallback) == s.Target) / (double)test.Count;
    }

    /// <summary>The channel selectors the game gave textures of each role in each format ("RGBA", "RRR1", "RG11"), where a role and format has at least eight to go on; the format's own majority otherwise.</summary>
    public static string EmitSwizzles(string game, IReadOnlyList<Sample> samples)
    {
        StringBuilder code = new();
        code.AppendLine($"        case TextureGame.{game}:");
        code.AppendLine("            switch (role + \"|\" + family)");
        code.AppendLine("            {");
        foreach (var group in samples.GroupBy(s => (s.Role, s.Target.Family)).Where(g => g.Count() >= 8).OrderBy(g => g.Key.Role, StringComparer.Ordinal).ThenBy(g => g.Key.Family, StringComparer.Ordinal))
        {
            string best = group.GroupBy(s => s.Swizzle).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
            code.AppendLine($"                case \"{group.Key.Role}|{group.Key.Family}\": return \"{best}\";");
        }

        code.AppendLine("            }");
        code.AppendLine();
        code.AppendLine("            switch (family)");
        code.AppendLine("            {");
        foreach (var group in samples.GroupBy(s => s.Target.Family).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            string best = group.GroupBy(s => s.Swizzle).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
            code.AppendLine($"                case \"{group.Key}\": return \"{best}\";");
        }

        code.AppendLine("            }");
        code.AppendLine();
        code.AppendLine("            break;");
        return code.ToString();
    }

    /// <summary>The fraction of <paramref name="test"/> whose selectors the rules learnt from <paramref name="train"/> give right, once the format is known.</summary>
    public static double SwizzleAccuracy(IReadOnlyList<Sample> train, IReadOnlyList<Sample> test)
    {
        Dictionary<(string, string), string> byRole = train.GroupBy(s => (s.Role, s.Target.Family)).Where(g => g.Count() >= 8).ToDictionary(g => g.Key, g => g.GroupBy(s => s.Swizzle).OrderByDescending(x => x.Count()).First().Key);
        Dictionary<string, string> byFamily = train.GroupBy(s => s.Target.Family).ToDictionary(g => g.Key, g => g.GroupBy(s => s.Swizzle).OrderByDescending(x => x.Count()).First().Key);
        return test.Count(s => (byRole.TryGetValue((s.Role, s.Target.Family), out string? w) ? w : byFamily.GetValueOrDefault(s.Target.Family, "RGBA")) == s.Swizzle) / (double)test.Count;
    }

    public static string Emit(string game, IReadOnlyList<Sample> samples, bool picture = true) =>
        picture ? EmitRules(game, samples) : WithoutPicture(() => EmitRules(game, samples));

    private static string EmitRules(string game, IReadOnlyList<Sample> samples)
    {
        Dictionary<string, Node> trees = Learn(samples);
        StoredFormat fallback = Majority(samples);
        StringBuilder code = new();
        code.AppendLine($"        case TextureGame.{game}:");
        code.AppendLine("            switch (role)");
        code.AppendLine("            {");
        foreach ((string role, Node tree) in trees.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            code.AppendLine($"                case \"{role}\":");
            Write(code, tree, 5);
        }

        code.AppendLine("                default: return new StoredFormat(TextureRules.UnlearntFamily, false);");
        code.AppendLine("            }");
        code.AppendLine();
        return code.ToString();
    }

    private static void Write(StringBuilder code, Node node, int indent)
    {
        string pad = new(' ', indent * 4);
        if (node is Leaf leaf)
        {
            code.AppendLine($"{pad}return new StoredFormat(\"{leaf.Target.Family}\", {(leaf.Target.Srgb ? "true" : "false")});");
            return;
        }

        Split split = (Split)node;
        string condition = split.Test switch
        {
            "prefix" => $"prefix == \"{split.Value}\"",
            "side" => $"side <= {split.Value}",
            "alpha" => "picture.HasAlpha",
            "grey" => "picture.IsGrey",
            "normal" => "picture.LooksLikeNormalMap",
            "detail" => $"picture.Detail <= {split.Value}",
            "contrast" => $"picture.Contrast <= {split.Value}",
            "colour" => $"picture.Colour <= {split.Value}",
            "clear" => $"picture.Clear <= {split.Value}",
            "coarse" => $"picture.Coarse <= {split.Value}",
            "flat" => $"picture.Flat <= {split.Value}",
            _ => "width == height",
        };
        code.AppendLine($"{pad}if ({condition})");
        code.AppendLine($"{pad}{{");
        Write(code, split.Yes, indent + 1);
        code.AppendLine($"{pad}}}");
        code.AppendLine();
        Write(code, split.No, indent);
    }
}
