using System.Runtime.InteropServices;

namespace BfresStudio;

/// <summary>Adds the installed studio to the system's menu of programs: the Start menu on Windows, the applications menu on Linux.</summary>
/// <remarks>It is best effort: the studio runs from its folder without an entry. Systems other than those two get none.</remarks>
internal static class MenuEntry
{
    // Makes the entry if the menu has none, as when the studio was installed before entries were made or the user removed it.
    public static void Ensure(string install)
    {
        if (!Exists()) Create(install);
    }

    private static bool Exists()
    {
        if (OperatingSystem.IsWindows()) return File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.DoNotVerify), "BfresStudio.lnk"));
        if (OperatingSystem.IsLinux()) return File.Exists(Path.Combine(UserFolders.Local, "applications", "BfresStudio.desktop"));
        return true;
    }

    public static void Create(string install)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                string menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.DoNotVerify);
                Directory.CreateDirectory(menu);
                WindowsShortcut.Write(Path.Combine(menu, "BfresStudio.lnk"), StudioProcess.Executable(install), AppIdentity.Id);
            }
            else if (OperatingSystem.IsLinux()) DesktopEntry.Write(install);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or InvalidCastException)
        {
            // Left without an entry: the installed copy still starts.
        }
    }
}
