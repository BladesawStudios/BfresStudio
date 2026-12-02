using System.Reflection;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>The window as the interface controller sees it when the interface is drawn at a multiple of the window's pixels: its size, and every resize it hears of, are in interface units.</summary>
/// <remarks>
/// The controller reads the window's size when it starts, on every resize and, in some versions, on every frame, and lays the interface out in that size. Handing it a size already divided by the scale means no
/// way it reads the size can bring the real pixels back, which is what left the interface drawn in a corner of the window on a screen that resizes the window itself. The framebuffer's size is the real one.
/// </remarks>
internal static class ScaledView
{
    // Window pixels per interface unit.
    public static float Divisor { get; set; } = 1f;

    public static IView Wrap(IView view)
    {
        IView proxy = DispatchProxy.Create<IView, ViewProxy>();
        ((ViewProxy)(object)proxy).Real = view;
        return proxy;
    }

    public static Vector2D<int> Units(Vector2D<int> pixels) => new(Math.Max((int)MathF.Round(pixels.X / Divisor), 1), Math.Max((int)MathF.Round(pixels.Y / Divisor), 1));

    private class ViewProxy : DispatchProxy
    {
        private readonly Dictionary<Delegate, Delegate> _listeners = [];

        public IView Real { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            string name = method!.Name;
            if (name == "get_Size") return Units((Vector2D<int>)Call(method, Real, args)!);
            if (name == "add_Resize" && args?[0] is Action<Vector2D<int>> listener)
            {
                Action<Vector2D<int>> scaled = size => listener(Units(size));
                _listeners[listener] = scaled;
                return Call(method, Real, [scaled]);
            }

            if (name == "remove_Resize" && args?[0] is Action<Vector2D<int>> removed)
                return _listeners.Remove(removed, out Delegate? kept) ? Call(method, Real, [kept]) : null;
            return Call(method, Real, args);
        }
    }

    private static object? Call(MethodInfo method, object target, object?[]? args)
    {
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException e) when (e.InnerException is not null) { throw e.InnerException; }
    }
}
