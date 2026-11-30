namespace BfresStudio;

/// <summary>A model as a game's actors name it: the file it is built into and its name there.</summary>
public sealed record ActorModel(string Project, string Model);

/// <summary>What one actor of a game says of its looks: the models it shows and the files it loads animations from beside theirs.</summary>
/// <remarks>Files are named as the actor names them, without folder or extension.</remarks>
public sealed record ActorEntry(string Actor, IReadOnlyList<ActorModel> Models, IReadOnlyList<string> Animations);

/// <summary>Where a game loads a model's animations from.</summary>
/// <remarks>
/// <see cref="Files"/> holds the names of the files, a file's name being the part before its first dot: the model's own, whose clips the game keeps beside the model, and those its actors load.
/// <see cref="Actors"/> names the actors that show the model, and is empty where none does. Actors that show this very model speak for it; where none does, those that show another model of its file.
/// </remarks>
public sealed record GameAnimations(IReadOnlyList<string> Actors, IReadOnlySet<string> Files)
{
    public static string NameOf(string path)
    {
        string name = Path.GetFileName(path);
        int dot = name.IndexOf('.');
        return dot < 0 ? name : name[..dot];
    }

    public static GameAnimations For(IEnumerable<ActorEntry> actors, ModelDocument document)
    {
        string project = NameOf(document.Path);
        HashSet<string> models = new(document.Models.Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
        bool OfFile(ActorModel m) => m.Project.Equals(project, StringComparison.OrdinalIgnoreCase);
        List<ActorEntry> showing = [], filed = [];
        foreach (ActorEntry actor in actors)
        {
            if (actor.Models.Any(m => OfFile(m) && models.Contains(m.Model))) showing.Add(actor);
            else if (actor.Models.Any(OfFile)) filed.Add(actor);
        }

        List<ActorEntry> found = showing.Count > 0 ? showing : filed;
        HashSet<string> files = new(found.SelectMany(a => a.Animations), StringComparer.OrdinalIgnoreCase) { project };
        return new GameAnimations([.. found.Select(a => a.Actor).Order(StringComparer.Ordinal)], files);
    }
}
