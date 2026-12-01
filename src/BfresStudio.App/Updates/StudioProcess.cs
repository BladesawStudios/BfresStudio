using System.Diagnostics;

namespace BfresStudio;

/// <summary>Starts a copy of the studio that is in another folder.</summary>
/// <remarks>The arguments go to it as they are, each as one, and it starts in its own folder.</remarks>
internal static class StudioProcess
{
    public static string Executable(string folder) => Path.Combine(folder, OperatingSystem.IsWindows() ? "BfresStudio.exe" : "BfresStudio");

    public static Process? Start(string folder, IEnumerable<string> args)
    {
        ProcessStartInfo start = new(Executable(folder)) { UseShellExecute = false, WorkingDirectory = folder };
        foreach (string argument in args) start.ArgumentList.Add(argument);
        return Process.Start(start);
    }
}
