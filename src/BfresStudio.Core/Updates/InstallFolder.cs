namespace BfresStudio;

/// <summary>Where the studio installs itself, and where an update waits before it is put there.</summary>
/// <remarks>Both are in the user's local application data: %LOCALAPPDATA% on Windows, and ~/.local/share (or XDG_DATA_HOME) on Linux, so installing asks for no rights and an update's files are only the user's.</remarks>
public static class InstallFolder
{
    public static string Default => Path.Combine(UserFolders.Local, "BfresStudio");

    public static string Staging => Path.Combine(UserFolders.Local, "BfresStudio-update");

    public static bool Is(string folder) => Same(folder, Default);

    public static bool Same(string a, string b) =>
        string.Equals(Whole(a), Whole(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string Whole(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
