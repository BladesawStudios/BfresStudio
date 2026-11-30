using System.Runtime.InteropServices;

namespace BfresStudio;

/// <summary>Tells the user something when the studio has no window of its own to say it in.</summary>
/// <remarks>Windows shows its own message box, which waits for the user. Elsewhere the text goes to the console the program was started from.</remarks>
internal static partial class SystemMessage
{
    private const uint MB_ICONERROR = 0x10, MB_SETFOREGROUND = 0x10000;

    public static void Show(string title, string text)
    {
        if (OperatingSystem.IsWindows()) _ = MessageBox(0, text, title, MB_ICONERROR | MB_SETFOREGROUND);
        else Console.Error.WriteLine($"{title}: {text}");
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
