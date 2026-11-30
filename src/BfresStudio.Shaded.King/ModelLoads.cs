namespace BfresStudio.Shaded.King;

/// <summary>What a finished preparation loads: the viewport's model, and the copy of it the material thumbnails are drawn from.</summary>
/// <remarks>Each runs on its own render thread. The copy is loaded only once a thumbnail is asked for, and may be cancelled.</remarks>
internal sealed record ModelLoads(Action View, Action<CancellationToken> Thumbnails);
