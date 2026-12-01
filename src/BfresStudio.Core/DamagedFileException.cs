namespace BfresStudio;

/// <summary>A file that cannot be read because what is in it is broken. The app says so in a notice.</summary>
/// <remarks>It is an <see cref="IOException"/>, so whatever tells the user of a file that cannot be read tells of this one too.</remarks>
public sealed class DamagedFileException(string path, Exception? inner = null, string? advice = null)
    : IOException($"{Path.GetFileName(path)} could not be read. {advice ?? "Get a fresh copy of it, or export it again."}", inner);
