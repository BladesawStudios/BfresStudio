using System.ComponentModel;
using System.Diagnostics;

namespace BfresStudio;

/// <summary>Puts a downloaded update in the installed copy's place, which the running copy cannot do to its own files.</summary>
/// <remarks>
/// The running copy starts the downloaded one with <see cref="Option"/> and ends. The downloaded one waits for it, copies itself into <see cref="InstallFolder.Default"/> and starts what is there. When the
/// files stay in use, nothing is changed, the user is told, and the old version starts again.
/// </remarks>
internal static class UpdateHandOver
{
    public const string Option = "--apply-update";
    private const int Attempts = 20;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(500), OldCopyEnds = TimeSpan.FromSeconds(30), Starting = TimeSpan.FromSeconds(1.5);

    public static bool Requested(string[] args) => args is [Option, _];

    // True when the downloaded copy is up and waiting for this one to end.
    public static bool Start(string build)
    {
        try
        {
            using Process? started = StudioProcess.Start(build, [Option, Environment.ProcessId.ToString()]);
            // It has this process to wait for, so one that has ended already could not run.
            return started is not null && !started.WaitForExit(Starting);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return false;
        }
    }

    public static void Apply(string[] args)
    {
        if (int.TryParse(args[1], out int old)) WaitFor(old);
        if (Place(AppContext.BaseDirectory) is { } failure)
            SystemMessage.Show("BfresStudio was not updated", $"{failure}\n\nClose every BfresStudio window and check for updates again.");
        if (File.Exists(StudioProcess.Executable(InstallFolder.Default))) StudioProcess.Start(InstallFolder.Default, [])?.Dispose();
    }

    // Null when the build is in place, otherwise why it is not. A file may be held a moment longer than the program that had it, by a virus scan for one.
    private static string? Place(string build)
    {
        if (ReleaseFiles.Read(build) is not { } release) return "The downloaded build has no list of its files.";
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                release.CopyTo(InstallFolder.Default);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt == Attempts) return e.Message;
                Thread.Sleep(Pause);
            }
        }
    }

    private static void WaitFor(int id)
    {
        try
        {
            using Process old = Process.GetProcessById(id);
            old.WaitForExit(OldCopyEnds);
        }
        catch (ArgumentException)
        {
            // It has ended already, which is what is waited for.
        }
    }
}
