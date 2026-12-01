namespace BfresStudio.Core.Tests;

public sealed class ReleaseFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bfs-release-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    // A build of the given version holding the named files, each saying which build it is from.
    private string Build(string name, string version, params string[] files)
    {
        string folder = Path.Combine(_folder, name);
        foreach (string file in files)
        {
            string path = Path.Combine([folder, .. file.Split('/', '\\')]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, name);
        }

        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, ReleaseFiles.ListName), [version, .. files]);
        return folder;
    }

    [Fact]
    public void OnlyTheListedFilesAreCopied()
    {
        string build = Build("new", "1.1.0", "app", "krs-pack\\tool", "owl-pack/tool");
        File.WriteAllText(Path.Combine(build, "someone-elses.txt"), "stays");
        string target = Path.Combine(_folder, "home");
        ReleaseFiles.Read(build)!.CopyTo(target);
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "krs-pack", "tool")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "owl-pack", "tool")));
        Assert.False(File.Exists(Path.Combine(target, "someone-elses.txt")));
        Assert.True(ReleaseFiles.Read(target)!.Complete);
        Assert.Equal(new Version(1, 1, 0, 0), ReleaseFiles.Read(target)!.Version);
    }

    [Fact]
    public void FilesOnlyTheOldBuildHadAreRemoved()
    {
        string target = Build("home", "1.0.0", "app", "gone", "removed/already");
        Directory.Delete(Path.Combine(target, "removed"), true);
        File.WriteAllText(Path.Combine(target, "kept.txt"), "the user's");
        ReleaseFiles.Read(Build("new", "1.1.0", "app"))!.CopyTo(target);
        Assert.False(File.Exists(Path.Combine(target, "gone")));
        Assert.True(File.Exists(Path.Combine(target, "kept.txt")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "app")));
    }

    [Fact]
    public void NothingChangesWhileAFileIsInUse()
    {
        string target = Build("home", "1.0.0", "app", "library");
        ReleaseFiles build = ReleaseFiles.Read(Build("new", "1.1.0", "app", "library"))!;
        using (new FileStream(Path.Combine(target, "library"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => build.CopyTo(target));
        Assert.Equal("home", File.ReadAllText(Path.Combine(target, "app")));
        Assert.Equal(new Version(1, 0, 0, 0), ReleaseFiles.Read(target)!.Version);
    }

    [Fact]
    public void ABuildIsNotCopiedOntoItselfNorWhenFilesAreMissing()
    {
        string build = Build("new", "1.1.0", "app", "library");
        Assert.Throws<IOException>(() => ReleaseFiles.Read(build)!.CopyTo(build + Path.DirectorySeparatorChar));
        Assert.True(File.Exists(Path.Combine(build, "app")));
        File.Delete(Path.Combine(build, "library"));
        Assert.False(ReleaseFiles.Read(build)!.Complete);
        Assert.ThrowsAny<IOException>(() => ReleaseFiles.Read(build)!.CopyTo(Path.Combine(_folder, "home")));
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("soon", "app")]
    [InlineData("1.0.0", "../outside")]
    [InlineData("1.0.0", "a\\..\\..\\outside")]
    [InlineData("1.0.0", "/etc/outside")]
    [InlineData("1.0.0", "C:\\outside")]
    public void AListThatIsNotToBeTrustedIsNoList(params string[] lines)
    {
        File.WriteAllLines(Path.Combine(_folder, ReleaseFiles.ListName), lines);
        Assert.Null(ReleaseFiles.Read(_folder));
    }

    [Fact]
    public void AFolderWithoutAListIsNoRelease() => Assert.Null(ReleaseFiles.Read(_folder));
}
