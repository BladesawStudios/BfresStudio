namespace BfresStudio;

/// <summary>The folder where everything prepared from the user's games is kept: the shader archives and packs of the models the shaded view has drawn, and the game renderer's shared assets.</summary>
/// <remarks>Everything in it is made again from the game files when it is asked for, so it can be deleted at any time; the next shaded view of a model prepares what it needs.</remarks>
public static class GameCache
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game");

    /// <summary>The size of the folder's files in bytes, 0 when there is none.</summary>
    public static long Size()
    {
        if (!Directory.Exists(Folder)) return 0;
        long total = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories))
                try { total += new FileInfo(file).Length; }
                catch (IOException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        return total;
    }

    /// <summary>Deletes what the folder holds. Returns how many files could not be deleted (in use by something else).</summary>
    public static int Clear()
    {
        if (!Directory.Exists(Folder)) return 0;
        int failed = 0;
        foreach (string file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories).ToList())
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; }
        }

        foreach (string directory in Directory.EnumerateDirectories(Folder, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).ToList())
        {
            try { Directory.Delete(directory, false); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        return failed;
    }
}
