using System.Formats.Tar;
using System.IO.Compression;
using System.Net;

namespace BfresStudio.Core.Tests;

public sealed class UpdateDownloaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bfs-download-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    // An archive of a build wrapped in a folder, as the publish scripts make it.
    private byte[] Archive(bool tarball, bool listed = true)
    {
        string source = Path.Combine(_folder, "source"), build = Path.Combine(source, "BfresStudio");
        Directory.CreateDirectory(build);
        File.WriteAllText(Path.Combine(build, "app"), "new");
        if (listed) File.WriteAllLines(Path.Combine(build, ReleaseFiles.ListName), ["2.0.0", "app"]);
        string archive = Path.Combine(_folder, "archive");
        if (tarball)
        {
            using FileStream file = File.Create(archive);
            using GZipStream gzip = new(file, CompressionMode.Compress);
            TarFile.CreateFromDirectory(source, gzip, false);
        }
        else ZipFile.CreateFromDirectory(source, archive);

        byte[] bytes = File.ReadAllBytes(archive);
        File.Delete(archive);
        Directory.Delete(source, true);
        return bytes;
    }

    private Task<string> Fetch(byte[] archive, string name, string version = "2.0.0", HttpStatusCode status = HttpStatusCode.OK)
    {
        UpdateInfo update = new(Version.Parse(version + ".0"), "", "https://example.com", "https://example.com/" + name);
        UpdateDownloader downloader = new(new HttpClient(new ReleaseServer(status, archive)), Path.Combine(_folder, "staging"));
        return downloader.FetchAsync(update, null, CancellationToken.None);
    }

    [Theory]
    [InlineData(false, "update.zip")]
    [InlineData(true, "update-linux-x64.tar.gz")]
    public async Task TheBuildIsFoundInsideTheArchive(bool tarball, string name)
    {
        string build = await Fetch(Archive(tarball), name);
        Assert.Equal("new", File.ReadAllText(Path.Combine(build, "app")));
        Assert.True(ReleaseFiles.Read(build)!.Complete);
    }

    [Fact]
    public async Task AnArchiveThatIsNotTheOfferedBuildIsRefused()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(Archive(false), "update.zip", "3.0.0"));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(Archive(false, false), "update.zip"));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch([1, 2, 3], "update.zip"));
        await Assert.ThrowsAsync<HttpRequestException>(() => Fetch([], "update.zip", status: HttpStatusCode.NotFound));
    }

    [Fact]
    public void LeftoversAreDiscarded()
    {
        string staging = Path.Combine(_folder, "staging");
        Directory.CreateDirectory(Path.Combine(staging, "files"));
        UpdateDownloader.Discard(staging);
        UpdateDownloader.Discard(staging);
        Assert.False(Directory.Exists(staging));
    }
}
