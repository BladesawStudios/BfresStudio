using System.Collections.Concurrent;

namespace BfresStudio.Shaded.King;

/// <summary>The material thumbnails a renderer has drawn, each with a stamp of what it was drawn from.</summary>
/// <remarks>A picture stays until a newer one of the same thing is drawn, so thumbnails do not blank while they are drawn again. Pictures are kept from the render thread and everything else is called from the window's.</remarks>
internal sealed class MaterialPictures<TKey, TStamp> where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, (TStamp Stamp, ShadedFrame Frame)> _drawn = new();
    private readonly Dictionary<TKey, TStamp> _asked = [];

    public (TStamp Stamp, ShadedFrame Frame)? Latest(TKey key) => _drawn.TryGetValue(key, out var drawn) ? drawn : null;

    // True when this picture has not been asked for with this stamp, which it then has been.
    public bool Ask(TKey key, TStamp stamp)
    {
        if (_asked.TryGetValue(key, out TStamp? asked) && EqualityComparer<TStamp>.Default.Equals(asked, stamp)) return false;
        _asked[key] = stamp;
        return true;
    }

    public void Keep(TKey key, TStamp stamp, ShadedFrame frame) => _drawn[key] = (stamp, frame);

    public void Clear()
    {
        _drawn.Clear();
        _asked.Clear();
    }
}
