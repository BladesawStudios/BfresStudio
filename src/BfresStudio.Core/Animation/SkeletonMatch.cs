namespace BfresStudio;

/// <summary>How well a skeletal animation fits a model, judged by the bone names they share.</summary>
/// <remarks>The share of moved bones the model has, so partial clips fit fully. <see cref="Enough"/> allows missing helper bones; game-loaded clips need only <see cref="Partly"/>.</remarks>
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
