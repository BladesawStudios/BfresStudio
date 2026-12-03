namespace BfresStudio;

/// <summary>Says how many further levels of detail each object of an import is given, and how much of the object each one keeps.</summary>
/// <remarks>
/// A level is stated as the share of the full object's triangles it keeps. An object that takes the place of one of its name gets that object's levels. Any other gets the levels most of the model's
/// objects have, each with the middle share among them, so a model whose objects have none gains none.
/// </remarks>
public static class DetailLevels
{
    public const int MostLevels = 12;

    // How the games step the levels down, measured on OoT, TotK and BotW: about a tenth of the object each level, never below a twentieth. One level or two (TotK, BotW) go lower at once.
    private const float Step = 0.105f, Smallest = 0.05f;

    // Gives every added object its detail levels, judged by the model as it was before the edit. A count asks for that many further levels on every object instead, which is for a file whose own
    // levels were lost: the shares it has are kept as far as they go and the rest step down as the games do.
    public static ModelEdit Given(ModelEdit edit, ModelData model, int? count = null)
    {
        IReadOnlyList<float> usual = Usual(model);
        return Given(edit, model, usual, count is { } wanted ? Math.Clamp(wanted, 0, MostLevels) : null);
    }

    // The shares of a given number of levels, starting from the ones there are.
    public static IReadOnlyList<float> Shares(IReadOnlyList<float> known, int count)
    {
        List<float> shares = [.. known.Take(count)];
        float last = shares.Count > 0 ? shares[^1] : 1f;
        float step = shares.Count == 0 ? count switch { 1 => 0.75f, 2 => 0.3f, _ => Step } : Step;
        while (shares.Count < count)
        {
            last = MathF.Max(last - step, MathF.Min(Smallest, last));
            shares.Add(last);
        }

        return shares;
    }

    // The shares an object gets when its levels are made again: its own as far as they go, else the model's usual ones.
    // No count keeps the number of levels the object has, or the model's usual number when it has none.
    public static IReadOnlyList<float> For(ShapeData shape, ModelData model, int? count)
    {
        IReadOnlyList<float> known = shape.Levels is { Count: > 0 } own ? own : Usual(model);
        return Shares(known, Math.Clamp(count ?? known.Count, 0, MostLevels));
    }

    // The most common level count, the larger one on a tie.
    public static IReadOnlyList<float> Usual(ModelData model)
    {
        var common = model.Shapes.Where(s => s.Indices.Length >= 3).Select(s => s.Levels ?? []).GroupBy(l => l.Count).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).FirstOrDefault();
        if (common is null) return [];
        return [.. Enumerable.Range(0, common.Key).Select(level => Middle([.. common.Select(l => l[level]).Order()]))];
    }

    private static ModelEdit Given(ModelEdit edit, ModelData model, IReadOnlyList<float> usual, int? count) => edit switch
    {
        Batch batch => batch with { Edits = [.. batch.Edits.Select(e => Given(e, model, usual, count))] },
        AddShapes add => add with { Shapes = [.. add.Shapes.Select(made => made with { Levels = Of(made, model, usual, count) })] },
        _ => edit,
    };

    private static IReadOnlyList<float> Of(NewShape made, ModelData model, IReadOnlyList<float> usual, int? count)
    {
        IReadOnlyList<float> known = model.Shapes.FirstOrDefault(s => s.Name == made.Name) is { } was ? was.Levels ?? [] : usual;
        return count is { } wanted ? Shares(known.Count > 0 ? known : usual, wanted) : known;
    }

    private static float Middle(float[] ordered) => (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2f;
}
