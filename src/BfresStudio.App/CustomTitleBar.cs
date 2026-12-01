using System.Runtime.InteropServices;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>Removes Windows' own title bar and frame so the interface can draw one itself, while keeping the window's resizing, snapping and dragging.</summary>
/// <remarks>
/// The window keeps its frame styles; the client area is simply made to cover the whole window (WM_NCCALCSIZE), and the window procedure answers Windows' hit tests: the window edges resize it
/// and the empty stretch of the top bar, which the interface reports in the state, drags it. Maximised, the window is inset by the frame width so it does not run off the screen. On other
/// platforms or when the window handle is not available <see cref="Install"/> returns false and the stock title bar stays.
/// </remarks>
internal static class CustomTitleBar
{
    private const uint WM_NCCALCSIZE = 0x0083, WM_NCHITTEST = 0x0084;
    private const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
    private const int GWLP_WNDPROC = -4, SM_CXSIZEFRAME = 32, SM_CXPADDEDBORDER = 92;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
    private const int ResizeBorder = 6;

    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);

    private static WndProc? _proc; // kept alive for the life of the process: native code holds the pointer
    private static nint _previous;
    private static StudioState? _state;

    public static bool Install(IWindow window, StudioState state)
    {
        if (!OperatingSystem.IsWindows() || window.Native?.Win32 is not { } native) return false;
        try
        {
            _state = state;
            _proc = Handle;
            _previous = SetWindowLongPtr(native.Hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_proc));
            if (_previous == 0) return false;
            Margins margins = new() { Top = 1 }; // a one-pixel frame keeps the window's shadow
            DwmExtendFrameIntoClientArea(native.Hwnd, ref margins);
            int on = 1;
            DwmSetWindowAttribute(native.Hwnd, 20, ref on, sizeof(int));
            SetWindowPos(native.Hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static nint Handle(nint hwnd, uint message, nint wParam, nint lParam)
    {
        if (message == WM_NCCALCSIZE && wParam != 0)
        {
            if (IsZoomed(hwnd))
            {
                int frame = GetSystemMetrics(SM_CXSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
                Rect rect = Marshal.PtrToStructure<Rect>(lParam); // the first member of the parameter block is the new window rectangle
                rect.Left += frame;
                rect.Top += frame;
                rect.Right -= frame;
                rect.Bottom -= frame;
                Marshal.StructureToPtr(rect, lParam, false);
            }

            return 0;
        }

        if (message == WM_NCHITTEST)
        {
            int x = (short)(lParam & 0xFFFF), y = (short)((lParam >> 16) & 0xFFFF);
            return HitTest(hwnd, x, y);
        }

        return CallWindowProc(_previous, hwnd, message, wParam, lParam);
    }

    private static nint HitTest(nint hwnd, int screenX, int screenY)
    {
        GetWindowRect(hwnd, out Rect window);
        int x = screenX - window.Left, y = screenY - window.Top, width = window.Right - window.Left, height = window.Bottom - window.Top;
        if (!IsZoomed(hwnd))
        {
            bool left = x < ResizeBorder, right = x >= width - ResizeBorder, top = y < ResizeBorder, bottom = y >= height - ResizeBorder;
            if (top && left) return HTTOPLEFT;
            if (top && right) return HTTOPRIGHT;
            if (bottom && left) return HTBOTTOMLEFT;
            if (bottom && right) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            if (bottom) return HTBOTTOM;
        }

        // The interface reports its title strip in window pixels (the window is per-monitor DPI aware, so its units are pixels).
        if (_state is { } state && state.Window.CustomTitleBar)
        {
            (float from, float to, float barHeight) = state.Window.TitleDragRegion;
            if (y < barHeight && x >= from && x < to) return HTCAPTION;
        }

        return HTCLIENT;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left, Right, Top, Bottom;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern nint CallWindowProc(nint previous, nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint hwnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(nint hwnd, ref Margins margins);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
