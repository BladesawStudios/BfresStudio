using System.Diagnostics;
using System.Numerics;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>Has the viewport's pictures drawn on a render thread, one at a time, and hands back the latest.</summary>
/// <remarks>
/// A picture is asked for when its key changes: <see cref="Next"/> returns the last one finished, and the same object until a newer one is. A picture asked for cheaply, at half the size on each
/// side, is drawn whole once its key has stayed the same for a moment.
/// </remarks>
internal sealed class ViewportPictures(ISharedContexts contexts)
{
    /// <summary>Everything a picture of the viewport depends on, so that another is asked for only when it would differ.</summary>
    /// <remarks>The version counts the changes of the model and of how it stands, and the look those of a renderer's own settings.</remarks>
    internal readonly record struct Key(Matrix4x4 View, float Fov, int Width, int Height, int Version, bool Supersampling, bool Haze, int Look);

    private const long SettleMilliseconds = 160;

    private readonly SharedPictures _pictures = new(contexts);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile bool _fine;
    private Key _asked;
    private long _changedAt;

    public bool Empty => _pictures.Empty;

    // Forgets the pictures, those being drawn included.
    public void Reset()
    {
        _pictures.Reset();
        _asked = default;
    }

    // The job reads what the picture depends on when it is made, on the caller's thread, and draws into a texture on the render thread.
    public ShadedFrame? Next(RenderThread thread, Key key, OrbitCamera camera, bool cheaply, Func<OrbitCamera, int, int, bool, Action<uint>> job)
    {
        if (key != _asked || _pictures.Empty && thread.Pending == 0)
        {
            _asked = key;
            _changedAt = _clock.ElapsedMilliseconds;
            Post(thread, key, camera, cheaply, job);
        }
        else if (!_fine && !_pictures.Empty && _clock.ElapsedMilliseconds - _changedAt >= SettleMilliseconds && thread.Pending == 0)
        {
            Post(thread, key, camera, false, job);
        }

        return _pictures.Latest();
    }

    private void Post(RenderThread thread, Key key, OrbitCamera camera, bool cheap, Func<OrbitCamera, int, int, bool, Action<uint>> job)
    {
        OrbitCamera copy = camera.PerspectiveCopy();
        int width = cheap ? Math.Max(16, key.Width / 2) : key.Width, height = cheap ? Math.Max(16, key.Height / 2) : key.Height, generation = _pictures.Generation;
        Action<uint> draw = job(copy, width, height, cheap);
        thread.Post(() =>
        {
            _pictures.Draw(thread.Gl, generation, copy, width, height, draw);
            _fine = !cheap;
        }, "render");
    }
}
