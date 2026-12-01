using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BfresStudio;

/// <summary>Tells the user something when the studio has no window of its own to say it in.</summary>
/// <remarks>
/// Windows shows its own message box. Linux shows one through zenity or kdialog, whichever the desktop has, and the text goes to the console as well, which is all there is where neither is installed. The
/// call waits for the user to close the box.
/// </remarks>
internal static partial class SystemMessage
{
    private const uint MB_ICONERROR = 0x10, MB_SETFOREGROUND = 0x10000;

    public static void Show(string title, string text)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = MessageBox(0, text, title, MB_ICONERROR | MB_SETFOREGROUND);
            return;
        }

        Console.Error.WriteLine($"{title}: {text}");
        if (OperatingSystem.IsLinux() && !Shown("zenity", "--error", "--no-markup", $"--title={title}", $"--text={text}"))
            Shown("kdialog", "--title", title, "--error", text);
    }

    // False when the program is not there.
    private static bool Shown(string program, params string[] arguments)
    {
        try
        {
            using Process? box = Process.Start(new ProcessStartInfo(program, arguments));
            box?.WaitForExit();
            return box is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
