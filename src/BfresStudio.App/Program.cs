namespace BfresStudio;

/// <summary>The entry point: runs the application and writes any unhandled exception to a log beside the executable before it exits.</summary>
/// <remarks>The program is a windowed one with no console, so the log is the only place a startup failure shows up. A first argument is a file to open at start.</remarks>
internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            new StudioApp(args.FirstOrDefault()).Run();
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), ex.ToString());
            return 1;
        }
    }
}
