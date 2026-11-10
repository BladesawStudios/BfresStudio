namespace BfresStudio;

/// <summary>The entry point: runs the application and writes any unhandled exception to a log beside the executable before it exits.</summary>
/// <remarks>The program is a windowed one with no console, so the log is the only place a startup failure shows up.</remarks>
internal static class Program
{
    private static int Main()
    {
        try
        {
            new StudioApp().Run();
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), ex.ToString());
            return 1;
        }
    }
}
