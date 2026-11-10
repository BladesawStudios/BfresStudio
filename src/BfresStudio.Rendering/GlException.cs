namespace BfresStudio.Rendering;

/// <summary>A GL failure, named by the pass and the resource it happened in.</summary>
/// <remarks>Thrown for a shader that does not compile or link and for an incomplete framebuffer; the message carries the driver log.</remarks>
public sealed class GlException(string pass, string resource, string detail) : Exception($"{pass}: {resource}: {detail}");
