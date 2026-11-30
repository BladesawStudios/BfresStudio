namespace BfresStudio;

/// <summary>Says how many further levels of detail each object of an import is given, and how much of the object each one keeps.</summary>
/// <remarks>
/// A level is stated as the share of the full object's triangles it keeps. An object that takes the place of one of its name gets that object's levels. Any other gets the levels most of the model's
/// objects have, each with the middle share among them, so a model whose objects have none gains none.
/// </remarks>
public static class DetailLevels
{
    // The edit with every object it adds given its levels, going by the model as it is before the edit.
    public static ModelEdit Given(ModelEdit edit, ModelData model)
    {
        IReadOnlyList<float> usual = Usual(model);
        return Given(edit, model, usual);
    }

    // The levels most of the model's objects have; where as many have one number of levels as another, the greater.
    public static IReadOnlyList<float> Usual(ModelData model)
    {
        var common = model.Shapes.Where(s => s.Indices.Length >= 3).Select(s => s.Levels ?? []).GroupBy(l => l.Count).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).FirstOrDefault();
        if (common is null) return [];
        return [.. Enumerable.Range(0, common.Key).Select(level => Middle([.. common.Select(l => l[level]).Order()]))];
    }

    private static ModelEdit Given(ModelEdit edit, ModelData model, IReadOnlyList<float> usual) => edit switch
    {
        Batch batch => batch with { Edits = [.. batch.Edits.Select(e => Given(e, model, usual))] },
        AddShapes add => add with { Shapes = [.. add.Shapes.Select(made => made with { Levels = model.Shapes.FirstOrDefault(s => s.Name == made.Name) is { } was ? was.Levels ?? [] : usual })] },
        _ => edit,
    };

    private static float Middle(float[] ordered) => (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2f;
}
