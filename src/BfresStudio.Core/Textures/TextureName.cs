namespace BfresStudio;

/// <summary>What a texture is for, read from its name the way the game names them: <c>Moriblin_Apron_Alb</c> is an <c>Alb</c>, made by a <c>Moriblin</c> set.</summary>
/// <remarks>
/// The role is the part after the last underscore once a trailing index (<c>.1</c>) is dropped, when it is short enough to be a kind; otherwise it is <c>?</c>. The prefix is the part before the first underscore,
/// which says which family of assets the texture belongs to (<c>Mt</c> for a material's own, <c>Land</c> for terrain) and which the game's choices follow a little.
/// </remarks>
public static class TextureName
{
    public const string Unknown = "?";

    public static string Role(string name)
    {
        string stem = Stem(name);
        string kind = stem[(stem.LastIndexOf('_') + 1)..];
        return kind.Length is > 1 and <= 6 && stem.Contains('_') ? kind : Unknown;
    }

    public static string Prefix(string name)
    {
        string stem = Stem(name);
        int at = stem.IndexOf('_');
        return at < 0 ? stem : stem[..at];
    }

    private static string Stem(string name)
    {
        int dot = name.LastIndexOf('.');
        return dot > 0 && !name.AsSpan(dot + 1).ContainsAnyExceptInRange('0', '9') ? name[..dot] : name;
    }
}
