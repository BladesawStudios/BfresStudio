namespace BfresStudio;

/// <summary>The folder where everything prepared from the user's games is kept: the shader archives, packs and compiled GPU programs of the models the shaded view has drawn, and the game renderers' shared assets.</summary>
/// <remarks>
/// It is the render cache every Bladesaw renderer shares (<see cref="BfShaderSharp.RenderCache"/>), so the studio and any other app that uses the renderers keep one copy of what was prepared. Everything in it
/// is made again from the game files when it is asked for, so it can be deleted at any time; the next shaded view of a model prepares what it needs.
/// </remarks>
public static class GameCache
{
    public static string Folder => BfShaderSharp.RenderCache.Root;

    // Where the studio kept it before the cache was shared.
    private static string Legacy => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game");

    /// <summary>The size of the cache's files in bytes, 0 when there is none.</summary>
    public static long Size() => BfShaderSharp.RenderCache.Size() + FolderSize(Legacy);

    /// <summary>Deletes everything in the cache, whichever renderer made it, and what the studio kept before it was shared. Returns how many files could not be deleted (in use by something else).</summary>
    public static int Clear()
    {
        int failed = BfShaderSharp.RenderCache.Clear();
        if (!Directory.Exists(Legacy)) return failed;
        foreach (string file in Directory.EnumerateFiles(Legacy, "*", SearchOption.AllDirectories).ToList())
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; }
        }

        try { Directory.Delete(Legacy, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return failed;
    }

    private static long FolderSize(string folder)
    {
        long total = 0;
        try
        {
            if (!Directory.Exists(folder)) return 0;
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                try { total += new FileInfo(file).Length; }
                catch (IOException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        return total;
    }
}
