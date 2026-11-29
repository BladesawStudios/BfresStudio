using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Hands pictures from a thread that draws them to the window's thread that shows them, as textures the two contexts share.</summary>
/// <remarks>
/// Three textures go round: the one on screen, the newest finished one and the one being drawn, so neither thread waits for the other to be done with a picture. <see cref="Draw"/> is called on
/// the drawing thread and returns once the card has finished the picture; the other members are called on the window's thread. <see cref="Latest"/> returns the same frame object until a newer
/// picture is there, and a frame stays whole until the call after the one that replaces it.
/// </remarks>
public sealed class SharedPictures(ISharedContexts contexts)
{
    private sealed class Slot
    {
        public uint Texture;
        public int Width, Height;
        // Signalled when the window's context is done reading the picture last shown from here.
        public nint Release;
        public ShadedFrame? Frame;
    }

    private const ulong Second = 1_000_000_000;

    private readonly object _gate = new();
    private readonly Slot[] _slots = [new(), new(), new()];
    private Slot? _shown, _ready;
    private ShadedFrame? _current;
    private int _generation;

    // Pictures drawn for an earlier generation than this are dropped.
    public int Generation
    {
        get
        {
            lock (_gate) return _generation;
        }
    }

    public bool Empty
    {
        get
        {
            lock (_gate) return _current is null && _ready is null;
        }
    }

    // Forgets the pictures, those being drawn included.
    public void Reset()
    {
        lock (_gate)
        {
            _generation++;
            _ready = null;
            _current = null;
        }
    }

    public void Draw(GL gl, int generation, OrbitCamera camera, int width, int height, Action<uint> draw)
    {
        Slot slot;
        nint release;
        lock (_gate)
        {
            slot = _slots.First(s => s != _shown && s != _ready);
            (release, slot.Release) = (slot.Release, 0);
        }

        if (release != 0)
        {
            gl.WaitSync(release, 0u, ulong.MaxValue);
            gl.DeleteSync(release);
        }

        if (slot.Width != width || slot.Height != height) Allocate(gl, slot, width, height);
        draw(slot.Texture);
        Finish(gl);
        lock (_gate)
        {
            if (generation != _generation) return;
            slot.Frame = new ShadedFrame(width, height, []) { Texture = slot.Texture, Camera = camera };
            _ready = slot;
        }
    }

    public ShadedFrame? Latest()
    {
        lock (_gate)
        {
            if (_ready is null) return _current;
            if (_shown is not null)
            {
                // The flush lets the drawing context see the fence.
                _shown.Release = contexts.Window.FenceSync(SyncCondition.SyncGpuCommandsComplete, SyncBehaviorFlags.None);
                contexts.Window.Flush();
            }

            _shown = _ready;
            _ready = null;
            return _current = _shown.Frame;
        }
    }

    private static unsafe void Allocate(GL gl, Slot slot, int width, int height)
    {
        if (slot.Texture == 0) slot.Texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, slot.Texture);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.BindTexture(TextureTarget.Texture2D, 0);
        (slot.Width, slot.Height) = (width, height);
    }

    // Waiting here keeps one picture in flight and lets the window's thread use a published one with no wait of its own.
    private static void Finish(GL gl)
    {
        nint done = gl.FenceSync(SyncCondition.SyncGpuCommandsComplete, SyncBehaviorFlags.None);
        try
        {
            for (int second = 0; second < 30; second++)
            {
                GLEnum state = gl.ClientWaitSync(done, SyncObjectMask.Bit, Second);
                if (state is GLEnum.AlreadySignaled or GLEnum.ConditionSatisfied) return;
                if (state == GLEnum.WaitFailed) break;
            }

            throw new InvalidOperationException($"Shared pictures: the card did not finish the picture ({gl.GetError()}).");
        }
        finally
        {
            gl.DeleteSync(done);
        }
    }
}
