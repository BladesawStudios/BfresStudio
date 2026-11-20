using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace BfresStudio.Shaded;

/// <summary>Talks to OwlRenderingSharp's render server: starts it, sends one command at a time and reads what it answers.</summary>
/// <remarks>
/// The server prepares a model of Ocarina of Time and draws it offscreen; the commands and answers are the lines its Protocol describes, with a frame following its FRAME line as raw RGBA. Calls are
/// blocking and must not overlap, so one thread at a time uses a client. A failed command raises <see cref="InvalidOperationException"/> with the server's message and leaves the server running; a
/// server that ended is reported the same way. The lighting and the hidden shapes are sent only when they differ from what the server was last told.
/// </remarks>
public sealed class OwlClient : IDisposable
{
    private Process? _process;
    private Stream? _out;
    private string? _look, _hide;

    public static string Executable => Path.Combine(AppContext.BaseDirectory, "owl", OperatingSystem.IsWindows() ? "OwlRenderingSharp.Server.exe" : "OwlRenderingSharp.Server");

    public static bool Available => File.Exists(Executable);

    /// <summary>Where the models and shader archives prepared from the user's romfs are kept.</summary>
    public static string Cache => BfShaderSharp.RenderCache.Folder("owl");

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    // The server is started on the first command.
    private Process Server()
    {
        if (_process is { HasExited: false }) return _process;
        _look = _hide = null;
        _process = Process.Start(new ProcessStartInfo(Executable)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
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
        if (line.StartsWith("FAIL ", StringComparison.Ordinal)) throw new InvalidOperationException(line[5..]);
        return line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..] : throw new InvalidOperationException($"The game renderer answered '{line}'.");
    }

    /// <summary>Prepares the model file and loads it; <paramref name="editedFile"/> is the plain BFRES to prepare instead of the file when the model has edits that are not saved.</summary>
    public void Open(string romfs, string name, string modelFile, IReadOnlyList<string> romfsPaths, string? editedFile, Action<string> status)
    {
        Send(string.Join('\t', "open " + romfs, Cache, name, modelFile, string.Join('|', romfsPaths), editedFile ?? ""));
        _hide = null;
        while (true)
        {
            string line = ReadLine();
            if (line == "READY") return;
            if (line.StartsWith("FAIL ", StringComparison.Ordinal)) throw new InvalidOperationException(line[5..]);
            if (line.StartsWith("STATUS ", StringComparison.Ordinal)) status(line[7..]);
        }
    }

    /// <summary>The lighting of the pictures that follow, as the line <see cref="LookLine"/> makes.</summary>
    public void Look(string line)
    {
        if (line == _look) return;
        Send(line);
        _look = line;
    }

    public static string LookLine(ShadedSettings s) => "look " + string.Join(' ', new[] { s.SunStrength, s.KeyLight, s.SunAzimuth, s.SunElevation, s.Reflections, s.Exposure, s.Wetness, s.FogDensity, s.Occlusion, s.Subsurface }.Select(F));

    /// <summary>Draws only the named shapes, without those of the hidden materials.</summary>
    public void Hide(IEnumerable<string> materials, IEnumerable<string> shapes)
    {
        string line = "hide " + string.Join('|', materials) + "\t" + string.Join('|', shapes);
        if (line == _hide) return;
        Send(line);
        _hide = line;
    }

    public ShadedFrame Render(OrbitCamera camera, int width, int height, int samples)
    {
        System.Numerics.Vector3 e = camera.Eye, t = camera.Target, u = camera.Up;
        Send($"render {width} {height} {F(e.X)} {F(e.Y)} {F(e.Z)} {F(t.X)} {F(t.Y)} {F(t.Z)} {F(u.X)} {F(u.Y)} {F(u.Z)} {F(camera.FovDegrees)} {F(MathF.Max(camera.NearPlane, 0.01f))} {F(camera.FarPlane)} {samples}");
        return ReadFrame();
    }

    /// <summary>One material alone, on a sphere or (with <paramref name="mesh"/>) as its shapes seen from that camera: eye, target, field of view in degrees, near and far.</summary>
    public ShadedFrame Preview(string material, int size, (System.Numerics.Vector3 Eye, System.Numerics.Vector3 Target, float Fov, float Near, float Far)? mesh)
    {
        string shape = mesh is { } m ? $"mesh\t{F(m.Eye.X)} {F(m.Eye.Y)} {F(m.Eye.Z)} {F(m.Target.X)} {F(m.Target.Y)} {F(m.Target.Z)} {F(m.Fov)} {F(m.Near)} {F(m.Far)}" : "sphere";
        Send($"preview {material}\t{size}\t{shape}");
        return ReadFrame();
    }

    private ShadedFrame ReadFrame()
    {
        string[] size = Answer("FRAME ").Split(' ');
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
