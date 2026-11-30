using BymlSharp;
using SarcSharp;

namespace BfresStudio.Import;

/// <summary>Reads what a Tears of the Kingdom or Switch 2 actor pack says of the actor's looks: the models of its ModelInfo and the files of its AnimationParam.</summary>
/// <remarks>The actor's parameter file points at both. Any of the three may build on a parent in the same pack, whose entries stand where the file has none of its own.</remarks>
internal static class SwitchActorReader
{
    // How far a chain of parents is followed, which also ends one that comes back round.
    private const int Depth = 8;

    public static ActorEntry? Read(string actor, SarcFile pack)
    {
        Dictionary<string, Byml> components = Components(pack, $"Actor/{actor}.engine__actor__ActorParam.bgyml");
        Dictionary<string, Byml> info = Component(pack, components, "ModelInfoRef"), animation = Component(pack, components, "AnimationRef");
        IEnumerable<Byml> shown = Items(info, "SubModels").Prepend(Byml.Map(info));
        List<ActorModel> models = [.. shown.Select(m => (Project: Text(m["ModelProjectName"]), Model: Text(m["FmdbName"])))
            .Where(m => m.Project.Length > 0 && m.Model.Length > 0).Select(m => new ActorModel(m.Project, m.Model)).Distinct()];
        List<string> files = [.. Items(animation, "AnimationResources").Select(r => Text(r["ModelProjectName"])).Where(f => f.Length > 0).Distinct()];
        return models.Count == 0 ? null : new ActorEntry(actor, models, files);
    }

    private static string Text(Byml? node) => node?.AsString() ?? "";

    private static IEnumerable<Byml> Items(Dictionary<string, Byml> map, string key) => map.TryGetValue(key, out Byml? list) && list.IsArray ? list.AsArray.Where(i => i.IsMap) : [];

    private static Dictionary<string, Byml> Component(SarcFile pack, Dictionary<string, Byml> components, string key) =>
        components.TryGetValue(key, out Byml? at) ? Merged(pack, Inside(Text(at))) : [];

    // The components of an actor, each taken from the nearest file of the chain that names it.
    private static Dictionary<string, Byml> Components(SarcFile pack, string path)
    {
        Dictionary<string, Byml> found = [];
        Byml? file = Document(pack, path);
        for (int i = 0; i < Depth && file is not null; i++)
        {
            if (file["Components"] is { IsMap: true } named)
                foreach (var (key, value) in named.AsMap) found.TryAdd(key, value);
            file = Document(pack, Inside(Text(file["$parent"])));
        }

        return found;
    }

    // A document with its chain of parents laid under it.
    private static Dictionary<string, Byml> Merged(SarcFile pack, string path)
    {
        Dictionary<string, Byml> whole = [];
        Byml? file = Document(pack, path);
        for (int i = 0; i < Depth && file is not null; i++)
        {
            foreach (var (key, value) in file.AsMap) whole.TryAdd(key, value);
            file = Document(pack, Inside(Text(file["$parent"])));
        }

        return whole;
    }

    private static Byml? Document(SarcFile pack, string path) =>
        path.Length > 0 && pack.TryGet(path, out SarcEntry? entry) && Byml.FromBinary(entry.Data) is { IsMap: true } root ? root : null;

    // A reference as the pack names the file: "?Component/X.bgyml" and "Work/Component/X.gyml" both name Component/X.bgyml.
    private static string Inside(string reference)
    {
        string path = reference.TrimStart('?');
        if (path.StartsWith("Work/", StringComparison.Ordinal)) path = path["Work/".Length..];
        return path.EndsWith(".gyml", StringComparison.Ordinal) ? path[..^".gyml".Length] + ".bgyml" : path;
    }
}
