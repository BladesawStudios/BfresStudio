using AampSharp;
using SarcSharp;

namespace BfresStudio.Import;

/// <summary>Reads what a Breath of the Wild actor pack says of the actor's looks: the models of its model list and the files its animation sequence list adds.</summary>
/// <remarks>The actor's link file names both lists. A model list names each model file by its folder and the models shown from it as units.</remarks>
internal static class BotwActorReader
{
    public static ActorEntry? Read(string actor, SarcFile pack)
    {
        ParameterObject? link = Root(pack, $"Actor/ActorLink/{actor}.bxml")?.Object("LinkTarget");
        if (link is null) return null;
        ParameterList? data = Root(pack, $"Actor/ModelList/{Text(link, "ModelUser")}.bmodellist")?.List("ModelData");
        List<ActorModel> models = [.. (data?.Lists ?? []).SelectMany(l => Units(l.Value)).Distinct()];
        ParameterList? added = Root(pack, $"Actor/ASList/{Text(link, "ASUser")}.baslist")?.List("AddReses");
        List<string> files = [.. (added?.Objects ?? []).Select(o => Text(o.Value, "Anim")).Where(f => f.Length > 0).Distinct()];
        return models.Count == 0 ? null : new ActorEntry(actor, models, files);
    }

    private static IEnumerable<ActorModel> Units(ParameterList model)
    {
        string folder = model.Object("Base") is { } held ? Text(held, "Folder") : "";
        if (folder.Length == 0) return [];
        return (model.List("Unit")?.Objects ?? []).Select(u => Text(u.Value, "UnitName")).Where(u => u.Length > 0).Select(unit => new ActorModel(folder, unit));
    }

    private static string Text(ParameterObject from, string name) => from[name]?.Text ?? "";

    private static ParameterList? Root(SarcFile pack, string path) => pack.TryGet(path, out SarcEntry? entry) ? ParameterIO.FromBinary(entry.Data).Root : null;
}
