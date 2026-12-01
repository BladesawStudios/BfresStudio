using System.Runtime.CompilerServices;

namespace BfresStudio;

/// <summary>What a file prepared for the game's renderer holds, by name, so an edit can be told apart from one that needs the file prepared again.</summary>
/// <remarks>
/// An edit the preparation already covers (deleting or hiding things, bringing them back) only changes what is drawn; one it does not (a new object, material, texture or skeleton, a rename) has the
/// file prepared again as it is now. The values of material parameters are not part of that: a renderer writes them into the model it has (<see cref="ParameterChanges"/>).
/// </remarks>
public sealed record PreparedCoverage(IReadOnlyList<ModelCoverage> Models, HashSet<string> Textures)
{
    public static PreparedCoverage Of(ModelDocument document) => new(
        [.. document.Models.Select(ModelCoverage.Of)],
        // What a texture was made from is part of it: a new picture may keep the size and format of the old one.
        [.. document.Textures.Select(t => $"{t.Name}:{t.Width}x{t.Height}:{t.Format}:{RuntimeHelpers.GetHashCode(t.Source)}")]);

    public ModelCoverage? Model(string name) => Models.FirstOrDefault(m => m.Name == name);

    // True when everything in the other coverage is in this one.
    public bool Covers(PreparedCoverage now) => now.Textures.IsSubsetOf(Textures) && now.Models.All(m => Model(m.Name)?.Covers(m) == true);
}
