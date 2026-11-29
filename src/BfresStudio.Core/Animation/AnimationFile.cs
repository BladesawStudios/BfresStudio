namespace BfresStudio;

/// <summary>The animations of one file, read whole.</summary>
/// <remarks>It is what a clip is played from; <see cref="AnimationEntry"/> is what is listed before a file has been read.</remarks>
public sealed record AnimationFile(string Path, IReadOnlyList<AnimationClip> Clips);
