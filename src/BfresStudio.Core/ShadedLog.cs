namespace BfresStudio;

/// <summary>The file in the user's application data folder that keeps what the decompiled view could not do, whole.</summary>
/// <remarks>The program has no console, so this is where a driver's log can be read. Failing to write it is not an error: the user has already been told of the failure itself.</remarks>
public static class ShadedLog
{
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "shaded.log");

    /// <summary>Adds the failure to the end of the file; returns false when it could not be written.</summary>
    public static bool Append(string path, string card, ShadedFailure failure)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {card}{Environment.NewLine}{failure.Detail}{Environment.NewLine}{Environment.NewLine}");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
