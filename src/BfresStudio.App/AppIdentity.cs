using System.Reflection;
using System.Runtime.InteropServices;
using Silk.NET.Core;
using Silk.NET.Windowing;
using StbImageSharp;

namespace BfresStudio;

/// <summary>What the shell knows the application by: one identity for the process, and the icon at every size for the window, so the taskbar, Alt+Tab and the title bar all show it.</summary>
/// <remarks>
/// Windows groups and draws a taskbar button by the process's AppUserModelID and takes its icon from the window; without an explicit ID a loose executable shows the host's generic icon until it is pinned,
/// and a window that sets no icon of its own shows the class icon of the windowing library. Both are set here, before the first window exists.
/// </remarks>
internal static partial class AppIdentity
{
    public const string Id = "BladesawStudios.BfresStudio";
    private static readonly string[] IconSizes = ["icon16.png", "icon32.png", "icon48.png", "icon64.png", "icon256.png"];

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SetCurrentProcessExplicitAppUserModelID(string appId);

    public static void Register()
    {
        if (!OperatingSystem.IsWindows()) return;
        try { SetCurrentProcessExplicitAppUserModelID(Id); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }

    /// <summary>Gives the window every size of the icon, the shell picks the one it needs for each place.</summary>
    public static void ApplyTo(IWindow window)
    {
        try
        {
            Assembly assembly = typeof(AppIdentity).Assembly;
            List<RawImage> images = [];
            foreach (string name in IconSizes)
            {
                using Stream? stream = assembly.GetManifestResourceStream(name);
                if (stream is null) continue;
                ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                images.Add(new RawImage(image.Width, image.Height, new Memory<byte>(image.Data)));
            }

            if (images.Count == 0) return;
            ReadOnlySpan<RawImage> span = images.ToArray();
            window.SetWindowIcon(span);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or NotImplementedException or IOException) { }
    }
}
