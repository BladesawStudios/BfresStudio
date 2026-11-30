namespace BfresStudio.Core.Tests;

public sealed class ShadedLogTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bfs-log-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private static ShadedFailure Failure(string reason) => new(reason, reason + " in full", true);

    [Fact]
    public void EachFailureIsAddedToTheEnd()
    {
        string path = Path.Combine(_folder, "logs", "shaded.log");
        Assert.True(ShadedLog.Append(path, "Some Graphics", Failure("first")));
        Assert.True(ShadedLog.Append(path, "Some Graphics", Failure("second")));
        string kept = File.ReadAllText(path);
        Assert.Contains("Some Graphics", kept);
        Assert.True(kept.IndexOf("first in full", StringComparison.Ordinal) < kept.IndexOf("second in full", StringComparison.Ordinal));
    }

    [Fact]
    public void AFileThatCannotBeWrittenIsSaidSo() => Assert.False(ShadedLog.Append(_folder, "Some Graphics", Failure("first")));
}
