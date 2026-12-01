namespace BfresStudio;

/// <summary>The files a published build of the studio is made of, as the list published with it says, and the copying of them into the folder it is installed in.</summary>
/// <remarks>
/// The list's first line is the version, then paths; only published builds have one, so dev builds never install. Copying removes files the old list named, writes the list last so a listed folder is
/// complete, and touches nothing if a file is in use.
/// </remarks>
public sealed class ReleaseFiles
{
    public const string ListName = "release-files.txt";

    private readonly string _folder;

    private ReleaseFiles(string folder, Version version, string[] paths) => (_folder, Version, Paths) = (folder, version, paths);

    public Version Version { get; }

    public IReadOnlyList<string> Paths { get; }

    // Null when there is no list or it can't be trusted.
    public static ReleaseFiles? Read(string folder)
    {
        try
        {
            string list = Path.Combine(folder, ListName);
            if (!File.Exists(list)) return null;
            string[] lines = [.. File.ReadAllLines(list).Select(l => l.Trim()).Where(l => l.Length > 0)];
            if (lines.Length < 2 || !AppVersion.TryParse(lines[0], out Version version)) return null;
            string[] paths = [.. lines.Skip(1).Select(Local)];
            return paths.All(Inside) ? new ReleaseFiles(folder, version, paths) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool Complete => Paths.All(p => File.Exists(Path.Combine(_folder, p)));

    // Throws IOException or UnauthorizedAccessException on failure.
    public void CopyTo(string target)
    {
        if (InstallFolder.Same(_folder, target)) throw new IOException("A build cannot be copied onto itself.");
        if (!Complete) throw new FileNotFoundException("The build is missing some of its files.");
        string[] old = [.. Read(target)?.Paths ?? []];
        foreach (string path in Paths.Concat(old)) MustBeFree(Path.Combine(target, path));
        Directory.CreateDirectory(target);
        File.Delete(Path.Combine(target, ListName));
        foreach (string file in old.Except(Paths, StringComparer.OrdinalIgnoreCase).Select(p => Path.Combine(target, p)).Where(File.Exists)) File.Delete(file);
        foreach (string path in Paths) Copy(path, target);
        Copy(ListName, target);
    }

    // Deleting first lets a program running from the old file on Linux keep it.
    private void Copy(string path, string target)
    {
        string to = Path.Combine(target, path);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Delete(to);
        File.Copy(Path.Combine(_folder, path), to);
    }

    private static void MustBeFree(string file)
    {
        if (File.Exists(file)) new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
    }

    private static string Local(string path) => path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    private static bool Inside(string path) => !Path.IsPathRooted(path) && !path.Contains(':') && !path.Split(Path.DirectorySeparatorChar).Contains("..");
}
