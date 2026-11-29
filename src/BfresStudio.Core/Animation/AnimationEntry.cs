namespace BfresStudio;

/// <summary>What is listed of one clip before its file is read: its name, length, looping, kind and which of the file's lists of names it moves.</summary>
/// <remarks><see cref="Rig"/> is an index into <see cref="AnimationEntry.Rigs"/>.</remarks>
public sealed record ClipEntry(string Name, int Frames, bool Loop, int Rig, ClipKind Kind = ClipKind.Skeletal);

/// <summary>A file that holds animations, as it is listed.</summary>
/// <remarks>
/// Clips of one file mostly move the same things, so each list of the names of bones or materials is kept once in <see cref="Rigs"/>. <see cref="Length"/> and <see cref="Written"/> are the file's when it was read, which tell
/// whether the entry still describes it.
/// </remarks>
public sealed record AnimationEntry(string Path, long Length, long Written, IReadOnlyList<IReadOnlyList<string>> Rigs, IReadOnlyList<ClipEntry> Clips)
{
    public static AnimationEntry Of(string path, long length, long written, IEnumerable<(string Name, int Frames, bool Loop, ClipKind Kind, IEnumerable<string> Targets)> clips)
    {
        List<IReadOnlyList<string>> rigs = [];
        Dictionary<string, int> known = new(StringComparer.Ordinal);
        List<ClipEntry> listed = [];
        foreach (var (name, frames, loop, kind, targets) in clips)
        {
            string[] rig = [.. targets.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
            string key = string.Join('\n', rig);
            if (!known.TryGetValue(key, out int index))
            {
                known[key] = index = rigs.Count;
                rigs.Add(rig);
            }

            listed.Add(new ClipEntry(name, frames, loop, index, kind));
        }

        return new AnimationEntry(path, length, written, rigs, listed);
    }

    // The listing of clips that are already read, for a file that is not indexed.
    public static AnimationEntry Of(string path, IEnumerable<AnimationClip> clips) =>
        Of(path, 0, 0, clips.Select(c => (c.Name, c.FrameCount, c.Loop, c.Kind, c.Targets)));
}
