using BfresStudio.Rendering;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>Further GL contexts sharing the window's textures, each that of a window of its own that is never shown.</summary>
/// <remarks>The hidden windows are kept for the life of the process, which releases them.</remarks>
internal sealed class SharedContexts(IWindow window, GL gl) : ISharedContexts
{
    private readonly List<IWindow> _hidden = [];

    public GL Window => gl;

    public IGLContext Create()
    {
        IWindow hidden = Silk.NET.Windowing.Window.Create(WindowOptions.Default with
        {
            IsVisible = false,
            Size = new(16, 16),
            VSync = false,
            API = window.API,
            SharedContext = window.GLContext,
        });
        hidden.Initialize();
        IGLContext context = hidden.GLContext ?? throw new InvalidOperationException("The hidden window has no GL context.");
        // Making a window makes its context current here; the render thread takes it, and this thread goes back to its own.
        context.Clear();
        window.GLContext!.MakeCurrent();
        _hidden.Add(hidden);
        return context;
    }
}
