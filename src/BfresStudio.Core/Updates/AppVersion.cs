namespace BfresStudio;

/// <summary>The version of the running studio, and how a release's tag compares with it.</summary>
/// <remarks>The number is the one set in Directory.Build.props. A release's tag is that number, with or without a leading "v" and a trailing label such as "-alpha", which is left out when comparing.</remarks>
public static class AppVersion
{
    public static Version Current { get; } = Filled(typeof(AppVersion).Assembly.GetName().Version ?? new Version(0, 0));

    public static string Text => Current.ToString(3);

    public static bool TryParse(string? tag, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag) || !Version.TryParse(tag.Trim().TrimStart('v', 'V').Split('-', '+')[0], out Version? read)) return false;
        version = Filled(read);
        return true;
    }

    // So 1.2 equals 1.2.0.
    private static Version Filled(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
}
