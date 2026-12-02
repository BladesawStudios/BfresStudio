using System.Reflection;
using System.Runtime.InteropServices;
using BfresStudio.UI;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>Draws the interface at the multiple of the window's size that the preferences ask for, and at the operating system's scale where they leave it to it.</summary>
/// <remarks>
/// The interface is laid out in units that are several window pixels each. Each frame <see cref="Apply"/> tells the controller a window smaller by the scale, which makes ImGui lay out in those units and the
/// controller draw them over the whole window, and <see cref="ScaledInput"/> divides the mouse to match. A new scale or text size rebuilds the font, which is rasterised at the pixels it is drawn in.
/// </remarks>
internal sealed class GuiScaling(IWindow window, StudioState state)
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float NormalDpi = 96f, MinWidth = 960f, MinHeight = 540f, MinScale = 0.75f;

    private static readonly FieldInfo Width = typeof(ImGuiController).GetField("_windowWidth", Private)!, Height = typeof(ImGuiController).GetField("_windowHeight", Private)!;
    private static readonly FieldInfo FontTexture = typeof(ImGuiController).GetField("_fontTexture", Private)!;
    private static readonly MethodInfo RecreateFont = typeof(ImGuiController).GetMethod("RecreateFontDeviceTexture", Private)!;

    // What the font was last made for.
    private float _scale = float.NaN, _text = float.NaN;

    // Window pixels per interface unit.
    public float Scale => Wanted();

    // How many pixels a unit of text takes in the framebuffer.
    public float RasterScale => Wanted() * Pixels();

    // For the controller's own start, which builds the font once.
    public void Remember()
    {
        (_scale, _text) = (Wanted(), state.Settings.TextSize);
        // Before the controller starts, which reads the size it is given.
        ScaledView.Divisor = _scale;
        ScaledInput.Divisor = _scale;
    }

    public void Apply(ImGuiController controller)
    {
        float scale = Wanted(), text = state.Settings.TextSize;
        if (scale != _scale || text != _text)
        {
            Fonts.Clear();
            Fonts.Load(scale * Pixels(), text);
            if (FontTexture.GetValue(controller) is IDisposable old) old.Dispose();
            RecreateFont.Invoke(controller, null);
            (_scale, _text) = (scale, text);
        }

        ScaledInput.Divisor = scale;
        ScaledView.Divisor = scale;
        state.Window.GuiScale = scale;
        Width.SetValue(controller, Math.Max((int)MathF.Round(window.Size.X / scale), 1));
        Height.SetValue(controller, Math.Max((int)MathF.Round(window.Size.Y / scale), 1));
    }

    // Says what the frame is drawn in, whatever the controller made of the window's size: the interface's units, over the whole framebuffer. The controller works these out itself, but not the same way in
    // every version or after every resize, and a wrong answer draws the interface in a corner of the window.
    public void Enforce()
    {
        var io = ImGuiNET.ImGui.GetIO();
        var units = ScaledView.Units(window.Size);
        io.DisplaySize = new System.Numerics.Vector2(units.X, units.Y);
        io.DisplayFramebufferScale = new System.Numerics.Vector2(window.FramebufferSize.X / (float)units.X, window.FramebufferSize.Y / (float)units.Y);
    }

    // The framebuffer is larger than the window on screens that scale the window themselves.
    private float Pixels() => window.FramebufferSize.X / (float)Math.Max(window.Size.X, 1);

    // Never so large that the window holds less than the interface needs, so a scale that is too big can still be undone.
    private float Wanted()
    {
        float asked = state.Settings.GuiScale > 0f ? state.Settings.GuiScale : SystemScale();
        float room = MathF.Min(window.Size.X / MinWidth, window.Size.Y / MinHeight);
        return MathF.Max(MathF.Min(asked, room), MinScale);
    }

    // Windows says how far the user has scaled the screen the window is on; elsewhere the system has already scaled the window.
    private float SystemScale()
    {
        if (!OperatingSystem.IsWindows() || window.Native?.Win32 is not { } native) return 1f;
        try
        {
            uint dpi = GetDpiForWindow(native.Hwnd);
            return dpi == 0 ? 1f : Math.Clamp(dpi / NormalDpi, 1f, 3f);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return 1f; }
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
