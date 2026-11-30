namespace BfresStudio;

/// <summary>How well a skeletal animation fits a model, judged by the bone names they share.</summary>
/// <remarks>
/// The fit is the share of the bones the animation moves that the model has, so a clip for part of a skeleton fits as well as one for all of it. A clip fits from <see cref="Enough"/> upwards, which allows
/// for the few helper bones a variant of a skeleton goes without. A clip the game itself loads for a model needs only <see cref="Partly"/>, since a game shares clips between skeletons that differ more.
/// </remarks>
public static class SkeletonMatch
{
    public const float Enough = 0.9f;
    public const float Partly = 0.5f;

    public static int Shared(IEnumerable<string> animated, ModelData model)
    {
        HashSet<string> own = [.. model.Skeleton.Select(b => b.Name)];
        return animated.Count(own.Contains);
    }

    // 0 for a clip that moves nothing.
    public static float Fit(IReadOnlyCollection<string> animated, IReadOnlySet<string> skeleton) =>
        animated.Count == 0 ? 0f : animated.Count(skeleton.Contains) / (float)animated.Count;
}
