namespace BfresStudio;

/// <summary>The version of the running studio, and how a release's tag compares with it.</summary>
/// <remarks>The number is the one set in Directory.Build.props. A release's tag is that number, with or without a leading "v".</remarks>
public static class AppVersion
{
    public static Version Current { get; } = Filled(typeof(AppVersion).Assembly.GetName().Version ?? new Version(0, 0));

    public static string Text => Current.ToString(3);

    public static bool TryParse(string? tag, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag) || !Version.TryParse(tag.Trim().TrimStart('v', 'V'), out Version? read)) return false;
        version = Filled(read);
        return true;
    }

    // A number left off counts as 0, so that 1.2 and 1.2.0 are one version.
    private static Version Filled(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
}
