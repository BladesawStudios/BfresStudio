using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace BfresStudio.Shaded.King;

/// <summary>Talks to KingRenderingSharp's snapshot server: starts it, sends one command at a time and reads what it answers.</summary>
/// <remarks>
/// The server prepares a model of Tears of the Kingdom or Breath of the Wild and draws it offscreen; the commands and answers are the lines its Protocol describes, with a frame following its
/// FRAME line as raw RGBA. Calls are blocking and must not overlap, so one thread at a time uses a client. A failed command raises <see cref="InvalidOperationException"/> with the server's message and
/// leaves the server running; a server that ended is reported the same way.
/// </remarks>
public sealed class SnapshotClient : IDisposable
{
    private Process? _process;
    private Stream? _out;

    public static string Executable => Path.Combine(AppContext.BaseDirectory, "king", OperatingSystem.IsWindows() ? "KingRenderingSharp.Snapshot.exe" : "KingRenderingSharp.Snapshot");

    public static bool Available => File.Exists(Executable);

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    // The server is started on the first command.
    private Process Server()
    {
        if (_process is { HasExited: false }) return _process;
        _process = Process.Start(new ProcessStartInfo(Executable)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("The game renderer did not start.");
        // Its diagnostics are read and dropped so a full pipe never stalls it.
        _process.ErrorDataReceived += (_, _) => { };
        _process.BeginErrorReadLine();
        _out = _process.StandardOutput.BaseStream;
        return _process;
    }

    private void Send(string line)
    {
        Process server = Server();
        server.StandardInput.Write(line + "\n");
        server.StandardInput.Flush();
    }

    private string ReadLine()
    {
        StringBuilder text = new();
        for (int b = _out!.ReadByte(); b != '\n'; b = _out.ReadByte())
        {
            if (b < 0) throw new InvalidOperationException("The game renderer ended.");
            text.Append((char)b);
        }

        return text.ToString().TrimEnd('\r');
    }

    private string Answer(string prefix)
    {
        string line = ReadLine();
        if (line.StartsWith(Protocol.Fail, StringComparison.Ordinal)) throw new InvalidOperationException(line[Protocol.Fail.Length..]);
        return line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..] : throw new InvalidOperationException($"The game renderer answered '{line}'.");
    }

    public void Open(ShadedGame game, string romfs, string cache, string name, string? modelFile, Action<string> status)
    {
        string target = game == ShadedGame.Botw ? "botw" : "totk";
        Send($"open {target}\t{romfs}\t{cache}\t{name}\t{modelFile}");
        while (true)
        {
            string line = ReadLine();
            if (line == Protocol.Ready) return;
            if (line.StartsWith(Protocol.Fail, StringComparison.Ordinal)) throw new InvalidOperationException(line[Protocol.Fail.Length..]);
            if (line.StartsWith(Protocol.Status, StringComparison.Ordinal)) status(line[Protocol.Status.Length..]);
        }
    }

    public void Hide(IEnumerable<string> materials) => Send("hide " + string.Join('|', materials));

    public void SetFieldHaze(bool enabled) => Send(enabled ? "haze 1" : "haze 0");

    public (Vector3 Min, Vector3 Max) Bounds()
    {
        Send("bounds");
        float[] v = [.. Answer(Protocol.Bounds).Split(' ').Select(t => float.Parse(t, CultureInfo.InvariantCulture))];
        return (new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
    }

    public ShadedFrame Render(OrbitCamera camera, int width, int height)
    {
        Vector3 e = camera.Eye, t = camera.Target, u = camera.Up;
        Send($"render {width} {height} {F(e.X)} {F(e.Y)} {F(e.Z)} {F(t.X)} {F(t.Y)} {F(t.Z)} {F(u.X)} {F(u.Y)} {F(u.Z)} {F(camera.FovDegrees)} {F(MathF.Max(camera.NearPlane, 0.01f))} {F(camera.FarPlane)}");
        return ReadFrame();
    }

    public ShadedFrame Preview(string material, int width, int height)
    {
        Send($"preview {material} {width} {height}");
        return ReadFrame();
    }

    private ShadedFrame ReadFrame()
    {
        string[] size = Answer(Protocol.Frame).Split(' ');
        int width = int.Parse(size[0], CultureInfo.InvariantCulture), height = int.Parse(size[1], CultureInfo.InvariantCulture);
        byte[] rgba = new byte[width * height * 4];
        _out!.ReadExactly(rgba);
        return new ShadedFrame(width, height, rgba);
    }

    /// <summary>Ends the server at once from another thread, whatever it is doing: the command being waited for fails, and the next command starts a new server.</summary>
    public void Abort()
    {
        try
        {
            if (_process is { HasExited: false } running)
            {
                running.Kill(true);
                running.WaitForExit(3000);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    /// <summary>Ends the server; the next command starts a new one.</summary>
    public void Stop()
    {
        Dispose();
        _process = null;
        _out = null;
    }

    public void Dispose()
    {
        if (_process is { HasExited: false } running)
        {
            try
            {
                Send("quit");
                if (!running.WaitForExit(2000)) running.Kill(true);
            }
            catch (IOException)
            {
                // The pipe closed first, which means the server is already gone.
            }
        }

        _process?.Dispose();
    }
}
