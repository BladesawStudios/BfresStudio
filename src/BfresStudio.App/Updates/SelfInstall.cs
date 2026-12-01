using System.ComponentModel;
using System.Diagnostics;

namespace BfresStudio;

/// <summary>Installs a published build the first time it runs from somewhere else, and hands over to the installed copy.</summary>
/// <remarks>
/// A build is copied into <see cref="InstallFolder.Default"/> when nothing whole is there or what is there is older, and the first install adds the studio to the system's menu. The installed copy is then
/// started with the same arguments. When any of that fails the studio runs from where it is.
/// </remarks>
internal static class SelfInstall
{
    // True when the installed copy was started, so that this one should end.
    public static bool TryHandOver(string[] args)
    {
        string here = AppContext.BaseDirectory, home = InstallFolder.Default;
        if (InstallFolder.Is(here) || ReleaseFiles.Read(here) is not { } release) return false;
        try
        {
            ReleaseFiles? installed = ReleaseFiles.Read(home);
            if (installed is not { Complete: true } || release.Version > installed.Version) release.CopyTo(home);
            if (installed is null) MenuEntry.Create(home);
            using Process? started = StudioProcess.Start(home, args.Select(Whole));
            return started is not null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return false;
        }
    }

    // The installed copy starts in another folder, so a file named from this one is named in full.
    private static string Whole(string argument) => !argument.StartsWith("--", StringComparison.Ordinal) && File.Exists(argument) ? Path.GetFullPath(argument) : argument;
}
