namespace BfresStudio.Core.Tests;

public sealed class ReleaseTextTests
{
    private const string Changelog = "# Changelog\r\n\r\n## [v1.1.0] - later\r\n\r\n- Second\r\n\r\n### More\r\n- Also\r\n\r\n## [1.0.0]\r\n- First\r\n\r\n## [0.9.0]\r\n";

    [Fact]
    public void AVersionsPartRunsToTheNextVersion()
    {
        Assert.Equal("- Second\n\n### More\n- Also", ChangelogReader.Section(Changelog, new Version(1, 1, 0, 0)));
        Assert.Equal("- First", ChangelogReader.Section(Changelog, new Version(1, 0, 0, 0)));
    }

    [Fact]
    public void AVersionWithoutAPartHasNone()
    {
        Assert.Null(ChangelogReader.Section(Changelog, new Version(2, 0, 0, 0)));
        Assert.Null(ChangelogReader.Section(Changelog, new Version(0, 9, 0, 0)));
    }

    [Fact]
    public void NotesLoseTheirMarkingsAndKeepTheirWords()
    {
        string plain = ReleaseNotesText.ToPlain("# Title\r\n\r\n![shot](a.png)\r\n\r\n\r\n- *one* <b>two</b> `release_files` and snake_case_name, __three__\r\n");
        Assert.Equal("Title\n\n- one two release_files and snake_case_name, three", plain);
    }

    [Fact]
    public void ShippedChangelogHasTheRunningVersion()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "CHANGELOG.md"))) folder = folder.Parent;
        Assert.NotNull(folder);
        Assert.NotNull(ChangelogReader.Section(File.ReadAllText(Path.Combine(folder.FullName, "CHANGELOG.md")), AppVersion.Current));
    }
}
