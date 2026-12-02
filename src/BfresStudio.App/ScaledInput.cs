using System.Numerics;
using System.Reflection;
using Silk.NET.Input;

namespace BfresStudio;

/// <summary>The input the interface reads when it is drawn at a multiple of the window's pixels: the mouse's position is divided by the scale, and everything else is the real input.</summary>
/// <remarks>
/// The interface controller reads the mouse's position in window pixels, and the interface is laid out in the smaller units the scale makes of them. <see cref="Divisor"/> is that scale. The app's own
/// input is untouched, so what works in window pixels (the pointer, the title bar) goes on doing so.
/// </remarks>
internal static class ScaledInput
{
    // Window pixels per interface unit.
    public static float Divisor { get; set; } = 1f;

    public static IInputContext Wrap(IInputContext input)
    {
        IInputContext proxy = DispatchProxy.Create<IInputContext, ContextProxy>();
        ((ContextProxy)(object)proxy).Real = input;
        return proxy;
    }

    private class ContextProxy : DispatchProxy
    {
        private IReadOnlyList<IMouse>? _mice;

        public IInputContext Real { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_Mice") return _mice ??= [.. Real.Mice.Select(Scaled)];
            return Call(method, Real, args);
        }

        private static IMouse Scaled(IMouse mouse)
        {
            IMouse proxy = DispatchProxy.Create<IMouse, MouseProxy>();
            ((MouseProxy)(object)proxy).Real = mouse;
            return proxy;
        }
    }

    private class MouseProxy : DispatchProxy
    {
        public IMouse Real { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            object? result = Call(method!, Real, args);
            return method!.Name == "get_Position" && result is Vector2 position ? position / Divisor : result;
        }
    }

    private static object? Call(MethodInfo method, object target, object?[]? args)
    {
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException e) when (e.InnerException is not null) { throw e.InnerException; }
    }
}
