using System.ComponentModel;
using System.Diagnostics;

namespace BfresStudio.Import;

/// <summary>Unpacks a mesh codec file the user picked, in a process of its own where the app names a program for it.</summary>
/// <remarks>
/// The decoder works on raw memory, and many a damaged file stops the whole process there, which no catch can prevent. The helper is the program started with <see cref="Argument"/>: it takes the file on
/// its input and gives the model on its output.
/// </remarks>
public static class MeshCodecProcess
{
    public const string Argument = "--unpack-mesh";

    // The helper's exit codes for a file it can't read; any other failure means the decoder died.
    private const int Damaged = 1, Unknown = 2;

    // Far past what the largest game model takes.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    // Null unpacks in this process.
    public static string? Helper { get; set; }

    public static byte[] Unpack(byte[] data, string path)
    {
        if (Helper is not { } helper) return ModelFiles.UnpackMc(data, path);
        using Process child = Start(helper);
        using MemoryStream model = new();
        Task reading = child.StandardOutput.BaseStream.CopyToAsync(model);
        // Drained so that a dying helper can't block on what it has to say.
        Task errors = child.StandardError.BaseStream.CopyToAsync(Stream.Null);
        try
        {
            child.StandardInput.BaseStream.Write(data);
            child.StandardInput.Close();
        }
        catch (IOException) { }

        if (!child.WaitForExit(Limit))
        {
            child.Kill();
            throw new DamagedFileException(path);
        }

        Task.WaitAll(reading, errors);
        return child.ExitCode switch
        {
            0 => model.ToArray(),
            Unknown => throw ModelFiles.UnknownCodec(path),
            _ => throw new DamagedFileException(path),
        };
    }

    // The helper's side; returns its exit code.
    public static int Serve(Stream input, Stream output)
    {
        using MemoryStream data = new();
        input.CopyTo(data);
        try { output.Write(ModelFiles.UnpackMc(data.ToArray(), "model.mc")); }
        catch (DamagedFileException) { return Damaged; }
        catch (InvalidDataException) { return Unknown; }
        output.Flush();
        return 0;
    }

    private static Process Start(string helper)
    {
        ProcessStartInfo start = new(helper, Argument) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        try { return Process.Start(start) ?? throw new IOException("The model could not be unpacked: its helper did not start."); }
        catch (Win32Exception e) { throw new IOException($"The model could not be unpacked: {e.Message}", e); }
    }
}
