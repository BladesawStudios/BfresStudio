using BfresStudio.Import;

namespace BfresStudio;

/// <summary>The entry point: runs the application and writes any unhandled exception to a log beside the executable before it exits.</summary>
/// <remarks>
/// Windowed, so the log is the only trace of startup failures. The first non-option argument is a file to open; <c>--render wireframe|clay|textured|shaded</c> sets the mode. Published builds first
/// self-install (<see cref="SelfInstall"/>) or apply updates (<see cref="UpdateHandOver"/>).
/// </remarks>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is [MeshCodecProcess.Argument]) return MeshCodecProcess.Serve(Console.OpenStandardInput(), Console.OpenStandardOutput());
        // Run through the dotnet host, which can't be started this way, models are unpacked in this process.
        if (Environment.ProcessPath is { } own && Path.GetFileNameWithoutExtension(own) != "dotnet") MeshCodecProcess.Helper = own;
        try
        {
            AppIdentity.Register();
            if (UpdateHandOver.Requested(args))
            {
                UpdateHandOver.Apply(args);
                return 0;
            }

            if (SelfInstall.TryHandOver(args)) return 0;
            string? file = args.FirstOrDefault(a => !a.StartsWith("--"));
            int render = Array.IndexOf(args, "--render");
            RenderMode? mode = render >= 0 && render + 1 < args.Length && Enum.TryParse(args[render + 1], true, out RenderMode parsed) ? parsed : null;
            new StudioApp(file, mode).Run();
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), ex.ToString());
            return 1;
        }
    }
}
