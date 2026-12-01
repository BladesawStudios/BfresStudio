namespace BfresStudio;

/// <summary>The folders a file sits in.</summary>
/// <remarks>Walking up them is how a game dump, a mod or a game is told from a path.</remarks>
public static class Folders
{
    // Nearest first, up to the root of the drive.
    public static IEnumerable<DirectoryInfo> Above(string path)
    {
        for (DirectoryInfo? folder = new(Path.GetDirectoryName(Path.GetFullPath(path))!); folder is not null; folder = folder.Parent) yield return folder;
    }
}
