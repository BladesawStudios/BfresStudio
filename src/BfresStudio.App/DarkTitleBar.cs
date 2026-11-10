using System.Runtime.InteropServices;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>Asks Windows to draw the window's title bar dark, so it matches the interface.</summary>
/// <remarks>Only Windows 10 build 18985 and later honour the request, and the call is ignored elsewhere; on other platforms it does nothing. A failure leaves the stock title bar.</remarks>
internal static class DarkTitleBar
{
    private const int UseImmersiveDarkMode = 20;

    public static void Apply(IWindow window)
    {
        if (!OperatingSystem.IsWindows() || window.Native?.Win32 is not { } native) return;
        int on = 1;
        DwmSetWindowAttribute(native.Hwnd, UseImmersiveDarkMode, ref on, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
