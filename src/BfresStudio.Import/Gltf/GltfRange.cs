namespace BfresStudio.Import;

/// <summary>What a shape key's slider stands for from its one end, 0, to its other, 1.</summary>
/// <remarks>
/// Blender holds a slider between 0 and 1 until told otherwise, which its glTF importer does not do for what an animation reaches. A value that stays within them is written as it is; one that leaves them is
/// written as how far it is from <see cref="Low"/> to <see cref="High"/>, whole numbers that its key's name then gives.
/// </remarks>
internal readonly record struct GltfRange(float Low, float High)
{
    public static GltfRange Plain { get; } = new(0f, 1f);

    public float Span => High - Low;

    // The narrowest range of whole numbers, no narrower than 0 to 1, that holds both.
    public static GltfRange Around(float least, float most) =>
        new(float.IsFinite(least) ? MathF.Min(0f, MathF.Floor(least)) : 0f, float.IsFinite(most) ? MathF.Max(1f, MathF.Ceiling(most)) : 1f);

    public float Slider(float value) => (value - Low) / Span;

    public float Value(float slider) => Low + slider * Span;
}
