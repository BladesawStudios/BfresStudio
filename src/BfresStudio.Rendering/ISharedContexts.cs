using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The window's GL context and further contexts that see its textures, for drawing on other threads.</summary>
/// <remarks><see cref="Create"/> is called on the window's thread and leaves the window's context current there. The context it returns is current nowhere, so one other thread can take it.</remarks>
public interface ISharedContexts
{
    // GL on the window's own context.
    GL Window { get; }

    IGLContext Create();
}
