namespace BfresStudio.Shaded.King;

/// <summary>The words the snapshot server answers with, which <see cref="SnapshotClient"/> reads.</summary>
/// <remarks>They are the answers of KingRenderingSharp's own Protocol, written once here because this project references none of that code.</remarks>
internal static class Protocol
{
    public const string Status = "STATUS ";
    public const string Ready = "READY";
    public const string Fail = "FAIL ";
    public const string Frame = "FRAME ";
    public const string Bounds = "BOUNDS ";
}
