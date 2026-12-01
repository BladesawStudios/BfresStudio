namespace BfresStudio;

/// <summary>The folders of the user's that the studio keeps things in.</summary>
/// <remarks>
/// A folder is named whether or not the system has made it yet: asked the plain way, Linux answers with nothing for one that is missing, which would put the files wherever the studio was started from.
/// </remarks>
public static class UserFolders
{
    // %APPDATA% on Windows; XDG_CONFIG_HOME, or ~/.config, on Linux.
    private static string Roaming => Of(Environment.SpecialFolder.ApplicationData);

    // %LOCALAPPDATA% on Windows; XDG_DATA_HOME, or ~/.local/share, on Linux.
    public static string Local => Of(Environment.SpecialFolder.LocalApplicationData);

    // Where the preferences and what the studio works out for itself are kept.
    public static string Studio => Path.Combine(Roaming, "BfresStudio");

    private static string Of(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
}
