using System.Runtime.InteropServices;

namespace BfresStudio;

/// <summary>Decides whether the window can come back where it was left.</summary>
/// <remarks>The size always can, within reason. The position only if the middle of the title bar is on a screen that is still there, which on Windows is checked against the whole desktop; elsewhere the system places the window.</remarks>
internal static class WindowRestore
{
    private const int MinWidth = 640, MinHeight = 400, VirtualLeft = 76, VirtualTop = 77, VirtualWidth = 78, VirtualHeight = 79;

    // Null when there is none or it is not worth restoring.
    public static WindowPlacement? Placement(WindowPlacement? saved) => saved is { Width: >= MinWidth, Height: >= MinHeight } ? saved : null;

    public static bool OnScreen(WindowPlacement placement)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            int left = GetSystemMetrics(VirtualLeft), top = GetSystemMetrics(VirtualTop), width = GetSystemMetrics(VirtualWidth), height = GetSystemMetrics(VirtualHeight);
            int x = placement.X + placement.Width / 2, y = placement.Y + 15;
            return x >= left && x < left + width && y >= top && y < top + height;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return false; }
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
