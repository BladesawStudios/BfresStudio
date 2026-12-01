using System.Formats.Tar;
using System.IO.Compression;

namespace BfresStudio;

/// <summary>Fetches an update's archive and unpacks it into a folder of its own, ready to be put in place.</summary>
/// <remarks>
/// The archive is a .zip, or a .tar.gz for Linux, and may or may not wrap the build in a folder: the build is found by its list of files (<see cref="ReleaseFiles"/>). A failure throws
/// <see cref="HttpRequestException"/>, <see cref="OperationCanceledException"/>, <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or <see cref="InvalidDataException"/>.
/// </remarks>
public sealed class UpdateDownloader(HttpClient http, string staging)
{
    private const int BufferSize = 81920;
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>Returns the folder that holds the unpacked build; progress goes from 0 to 1.</summary>
    public async Task<string> FetchAsync(UpdateInfo update, IProgress<float>? progress, CancellationToken cancel)
    {
        string url = update.DownloadUrl ?? throw new InvalidDataException("The release has no download for this system.");
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        Directory.CreateDirectory(staging);
        bool tarball = url.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase);
        string archive = Path.Combine(staging, tarball ? "update.tar.gz" : "update.zip");
        await DownloadAsync(url, archive, progress, limit.Token);
        string unpacked = Path.Combine(staging, "files");
        Directory.CreateDirectory(unpacked);
        if (tarball)
        {
            await using FileStream file = File.OpenRead(archive);
            await using GZipStream gzip = new(file, CompressionMode.Decompress);
            await TarFile.ExtractToDirectoryAsync(gzip, unpacked, false, limit.Token);
        }
        else ZipFile.ExtractToDirectory(archive, unpacked);

        File.Delete(archive);
        return Build(unpacked, update.Version);
    }

    // Best effort: what is left of an update that was put in place, or given up, only takes room.
    public static void Discard(string staging)
    {
        try
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The program that put the update in place may still be closing; the next start tries again.
        }
    }

    private async Task DownloadAsync(string url, string to, IProgress<float>? progress, CancellationToken cancel)
    {
        using HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        long? length = response.Content.Headers.ContentLength;
        await using Stream from = await response.Content.ReadAsStreamAsync(cancel);
        await using FileStream file = File.Create(to);
        byte[] buffer = new byte[BufferSize];
        long done = 0;
        int read;
        while ((read = await from.ReadAsync(buffer, cancel)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, read), cancel);
            done += read;
            if (length is > 0) progress?.Report((float)done / length.Value);
        }
    }

    // The folder with the list of files, which has to be a whole build of the version that was offered.
    private static string Build(string unpacked, Version version)
    {
        string? list = Directory.EnumerateFiles(unpacked, ReleaseFiles.ListName, SearchOption.AllDirectories).OrderBy(p => p.Length).FirstOrDefault();
        string folder = list is null ? unpacked : Path.GetDirectoryName(list)!;
        if (ReleaseFiles.Read(folder) is not { Complete: true } release) throw new InvalidDataException("The download is not a whole build of the studio.");
        if (release.Version != version) throw new InvalidDataException($"The download is version {release.Version.ToString(3)}, not {version.ToString(3)}.");
        return folder;
    }
}
