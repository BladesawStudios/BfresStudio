using SarcSharp;

namespace BfresStudio.Import;

/// <summary>An actor pack of a game or mod: where it is, which actor it is of, the file on disk that holds it and how to get its bytes as stored.</summary>
internal sealed record ActorPack(string Path, string Actor, FileInfo Holder, Func<byte[]> Read);

/// <summary>Finds the actor packs of a romfs or mod folder.</summary>
/// <remarks>
/// Tears of the Kingdom and the Switch 2 game keep them in Pack/Actor. Breath of the Wild keeps most in Actor/Pack and some inside two of its boot packs; one of those is named by the boot pack's path, a bar and
/// its name inside, and a loose pack of the same actor stands in for it.
/// </remarks>
internal static class ActorPacks
{
    private static readonly string[] BootPacks = ["TitleBG.pack", "Bootup.pack"];

    public static IEnumerable<ActorPack> Of(string folder) => Packed(folder).Concat(Loose(folder, "Pack", "Actor", "*.pack.zs")).Concat(Loose(folder, "Actor", "Pack", "*.sbactorpack"));

    private static IEnumerable<ActorPack> Loose(string folder, string first, string second, string pattern)
    {
        string path = System.IO.Path.Combine(folder, first, second);
        if (!Directory.Exists(path)) return [];
        return new DirectoryInfo(path).EnumerateFiles(pattern).Select(f => new ActorPack(f.FullName, Name(f.Name), f, () => File.ReadAllBytes(f.FullName)));
    }

    private static IEnumerable<ActorPack> Packed(string folder)
    {
        foreach (string boot in BootPacks)
        {
            FileInfo holder = new(System.IO.Path.Combine(folder, "Pack", boot));
            if (!holder.Exists) continue;
            SarcFile outer;
            try { outer = SarcFile.FromFile(holder.FullName); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { continue; }
            foreach (SarcEntry entry in outer.Entries.Where(e => e.Name.EndsWith(".sbactorpack", StringComparison.OrdinalIgnoreCase)))
                yield return new ActorPack($"{holder.FullName}|{entry.Name}", Name(entry.Name), holder, () => entry.Data);
        }
    }

    private static string Name(string file) => GameAnimations.NameOf(file);
}
