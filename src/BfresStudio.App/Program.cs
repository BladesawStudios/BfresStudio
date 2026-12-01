namespace BfresStudio;

/// <summary>The entry point: runs the application and writes any unhandled exception to a log beside the executable before it exits.</summary>
/// <remarks>
/// The program is a windowed one with no console, so the log is the only place a startup failure shows up. The first argument that is not an option is a file to open at start, and `--render wireframe|clay|textured|shaded` starts in that render mode.
/// Before any of that, a published build run from outside its folder installs itself (<see cref="SelfInstall"/>), and a downloaded update puts itself in place (<see cref="UpdateHandOver"/>).
/// </remarks>
internal static class Program
{
    private static int Main(string[] args)
    {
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
