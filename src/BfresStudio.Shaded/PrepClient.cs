using System.Diagnostics;

namespace BfresStudio.Shaded;

/// <summary>Prepares models for Owl in the prepare process beside the studio, which is started once and kept, so every model after the first is prepared by code that is already compiled.</summary>
/// <remarks>
/// One model is prepared at a time. A prepare process that ends is started again by the next model. Where the process is not beside the studio (a layout without it), the model is prepared in this process.
/// </remarks>
public sealed class PrepClient : IDisposable
{
    public static PrepClient Shared { get; } = new();

    public static string Executable => Path.Combine(AppContext.BaseDirectory, "prep", OperatingSystem.IsWindows() ? "BfresStudio.Prep.exe" : "BfresStudio.Prep");

    public static bool Available => File.Exists(Executable);

    private readonly object _gate = new();
    private Process? _process;

    private Process Server()
    {
        if (_process is { HasExited: false } running) return running;
        _process = Process.Start(new ProcessStartInfo(Executable)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        }) ?? throw new InvalidOperationException("The model preparer did not start.");
        // Its diagnostics are read and dropped so a full pipe never stalls it.
        _process.ErrorDataReceived += (_, _) => { };
        _process.BeginErrorReadLine();
        return _process;
    }

    /// <summary>Prepares one model file against the romfs, as <see cref="ShaderCache.PrepareModel"/> does, and tells <paramref name="stage"/> what is being done.</summary>
    public PreparedModel Prepare(string romfs, string modelPath, IReadOnlyList<string> romfsPaths, IProgress<string>? stage, byte[]? edited)
    {
        if (!Available) return ShaderCache.PrepareModel(romfs, modelPath, romfsPaths, stage, edited);
        string? editedFile = null;
        try
        {
            if (edited is not null)
            {
                Directory.CreateDirectory(ShaderCache.Folder);
                editedFile = Path.Combine(ShaderCache.Folder, "edited-" + Guid.NewGuid().ToString("N") + ".bfres");
                File.WriteAllBytes(editedFile, edited);
            }

            lock (_gate)
            {
                Process process = Server();
                try
                {
                    process.StandardInput.Write(string.Join('\t', "prepare", romfs, modelPath, editedFile ?? "", string.Join('|', romfsPaths)) + "\n");
                    process.StandardInput.Flush();
                    PreparedModel? result = null;
                    while (true)
                    {
                        string? line = process.StandardOutput.ReadLine() ?? throw new IOException("The model preparer ended while it was working.");
                        if (line == "END") break;
                        if (line.StartsWith("STAGE ", StringComparison.Ordinal)) stage?.Report(line[6..]);
                        else if (line.StartsWith("RESULT ", StringComparison.Ordinal))
                        {
                            string[] field = line[7..].Split('\t');
                            result = new PreparedModel(field[0], field[1], field[2]);
                        }
                        else if (line.StartsWith("FAIL ", StringComparison.Ordinal)) throw new InvalidDataException(line[5..]);
                    }

                    return result ?? throw new InvalidDataException("The model preparer finished without a result.");
                }
                catch (IOException)
                {
                    Stop();
                    throw;
                }
            }
        }
        finally
        {
            if (editedFile is not null)
            {
                try { File.Delete(editedFile); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Ends the prepare process; the next model starts a new one. Used before the cache folder is deleted.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            try
            {
                if (_process is { HasExited: false } running)
                {
                    running.StandardInput.Write("quit\n");
                    running.StandardInput.Flush();
                    if (!running.WaitForExit(2000)) running.Kill(true);
                }
            }
            catch (Exception e) when (e is IOException or InvalidOperationException) { }

            _process?.Dispose();
            _process = null;
        }
    }

    public void Dispose() => Stop();
}
