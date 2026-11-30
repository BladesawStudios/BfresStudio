using BfresSharp;
using BfresSharp.Model;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Lists the animation files of a game's Model folder and of a mod's, with the clips in each and the bones or materials they move, so that a model's animations can be found without opening files one by one.</summary>
/// <remarks>
/// A game has thousands of clips in well over a thousand compressed files, so they are read on every core and the listing is kept for the next start. A file listed before is only read again when its size
/// or time has changed. A mod's file stands in for the game's file of the same name. A file that cannot be read is left out.
/// </remarks>
public static class AnimationIndexer
{
    public static IReadOnlyList<AnimationEntry> Saved(string romfs) => SavedPerRomfs.Load<List<AnimationEntry>>(CachePath(romfs)) ?? [];

    // Files the game's actors load animations from are listed too, where their names do not tell they hold any.
    public static IReadOnlyList<AnimationEntry> Build(string romfs, string? mod, IReadOnlyList<AnimationEntry> saved, Action<string>? progress = null, CancellationToken cancel = default,
        IEnumerable<ActorEntry>? actors = null)
    {
        Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);
        string[] loaded = [.. (actors ?? []).SelectMany(a => a.Animations).Distinct(StringComparer.OrdinalIgnoreCase)];
        foreach (string folder in new[] { romfs, mod }.OfType<string>())
        {
            string models = Path.Combine(folder, MaterialCatalogueBuilder.ModelFolder);
            // Breath of the Wild names a few such files as it names model files.
            IEnumerable<string> unmarked = loaded.Select(name => Path.Combine(models, name + ".sbfres")).Where(File.Exists);
            foreach (string file in FilesOf(models).Concat(unmarked)) files[Path.GetFileName(file)] = file;
        }

        Dictionary<string, AnimationEntry> known = saved.DistinctBy(e => e.Path).ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase);
        using ZsDic? dictionaries = ModelFiles.HasDictionaries(romfs) ? ZsDic.FromRomfs(romfs) : null;
        using BfShaderSharp.Assets.RomfsFiles game = new(romfs);
        IReadOnlyDictionary<ulong, string>? names = game.ExternalNames();
        string[] paths = [.. files.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase).Select(f => f.Value)];
        AnimationEntry?[] entries = new AnimationEntry?[paths.Length];
        int done = 0;
        Parallel.For(0, paths.Length, new ParallelOptions { CancellationToken = cancel }, i =>
        {
            entries[i] = Entry(romfs, paths[i], known, dictionaries, names);
            if (Interlocked.Increment(ref done) % 50 == 0) progress?.Invoke($"Finding animations: {done:N0} of {paths.Length:N0} files");
        });

        List<AnimationEntry> listed = [.. entries.OfType<AnimationEntry>()];
        if (listed.Count > 0) SavedPerRomfs.Save(CachePath(romfs), listed);
        return listed;
    }

    public static IEnumerable<string> FilesOf(string folder) => !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder).Where(IsNamedForAnimations);

    // Switch 1 and 2 name animation files .anim.bfres, and Breath of the Wild ends their names in _Animation.
    public static bool IsNamedForAnimations(string path) =>
        new[] { ".anim.bfres.zs", ".anim.bfres", "_Animation.sbfres" }.Any(end => path.EndsWith(end, StringComparison.OrdinalIgnoreCase));

    private static string CachePath(string romfs) => SavedPerRomfs.PathOf("animations2", romfs);

    private static AnimationEntry? Entry(string romfs, string path, Dictionary<string, AnimationEntry> known, ZsDic? dictionaries, IReadOnlyDictionary<ulong, string>? names)
    {
        try
        {
            FileInfo info = new(path);
            if (known.TryGetValue(path, out AnimationEntry? old) && old.Length == info.Length && old.Written == info.LastWriteTimeUtc.Ticks) return old;
            ResFile file = BfresFile.Read(ModelFiles.ReadModel(romfs, Path.GetRelativePath(romfs, path), dictionaries));
            return AnimationEntry.Of(path, info.Length, info.LastWriteTimeUtc.Ticks, ClipListing.Of(file, names));
        }
        catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException) { return null; }
    }
}
