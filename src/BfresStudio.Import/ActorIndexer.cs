using SarcSharp;
using Yaz0Sharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>One actor pack as it was read: its file's size and time then, and what it says of the actor, where it shows a model.</summary>
public sealed record ActorFile(string Path, long Length, long Written, ActorEntry? Actor);

/// <summary>Lists what every actor of a game and of a mod shows and loads, so that the animations the game gives a model can be told.</summary>
/// <remarks>
/// A game has thousands of actor packs, so they are read on every core and the listing is kept for the next start; a pack listed before is only read again when its file's size or time has changed. A mod's
/// pack stands in for the game's pack of the same actor. A pack that cannot be read is listed as showing nothing.
/// </remarks>
public static class ActorIndexer
{
    public static IReadOnlyList<ActorFile> Saved(string romfs) => SavedPerRomfs.Load<List<ActorFile>>(CachePath(romfs)) ?? [];

    public static IReadOnlyList<ActorEntry> Actors(IEnumerable<ActorFile> files) => [.. files.Select(f => f.Actor).OfType<ActorEntry>()];

    public static IReadOnlyList<ActorFile> Build(string romfs, string? mod, IReadOnlyList<ActorFile> saved, Action<string>? progress = null, CancellationToken cancel = default)
    {
        Dictionary<string, ActorPack> packs = new(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in new[] { romfs, mod }.OfType<string>())
            foreach (ActorPack pack in ActorPacks.Of(folder)) packs[pack.Actor] = pack;
        Dictionary<string, ActorFile> known = saved.DistinctBy(f => f.Path).ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
        using ZsDic? dictionaries = ModelFiles.HasDictionaries(romfs) ? ZsDic.FromRomfs(romfs) : null;
        ActorPack[] ordered = [.. packs.Values.OrderBy(p => p.Actor, StringComparer.OrdinalIgnoreCase)];
        ActorFile[] files = new ActorFile[ordered.Length];
        int done = 0;
        Parallel.For(0, ordered.Length, new ParallelOptions { CancellationToken = cancel }, i =>
        {
            files[i] = Listed(ordered[i], known, dictionaries);
            if (Interlocked.Increment(ref done) % 500 == 0) progress?.Invoke($"Reading actors: {done:N0} of {ordered.Length:N0}");
        });

        if (files.Length > 0) SavedPerRomfs.Save(CachePath(romfs), files);
        return files;
    }

    private static string CachePath(string romfs) => SavedPerRomfs.PathOf("actors1", romfs);

    private static ActorFile Listed(ActorPack pack, Dictionary<string, ActorFile> known, ZsDic? dictionaries)
    {
        long length = pack.Holder.Length, written = pack.Holder.LastWriteTimeUtc.Ticks;
        if (known.TryGetValue(pack.Path, out ActorFile? old) && old.Length == length && old.Written == written) return old;
        try { return new ActorFile(pack.Path, length, written, Read(pack, dictionaries)); }
        catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException) { return new ActorFile(pack.Path, length, written, null); }
    }

    private static ActorEntry? Read(ActorPack pack, ZsDic? dictionaries)
    {
        byte[] data = pack.Read();
        if (Yaz0.IsCompressed(data)) return BotwActorReader.Read(pack.Actor, SarcFile.FromBinary(Yaz0.Decompress(data)));
        if (dictionaries is not null && ZsDic.IsCompressed(data)) data = dictionaries.Decompress(data, pack.Path);
        return SwitchActorReader.Read(pack.Actor, SarcFile.FromBinary(data));
    }
}
