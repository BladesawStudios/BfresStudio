namespace BfresStudio.Import;

/// <summary>Reads from a glTF file so that one with broken contents is told of as damaged.</summary>
/// <remarks>What a reader hits in a broken file, from a missing property to a number out of range, becomes a <see cref="DamagedFileException"/>.</remarks>
internal static class GltfReading
{
    // A missing or wrongly typed part of the file surfaces as one of these; the file's own checks throw FormatException.
    public static T Of<T>(string path, Func<T> read)
    {
        try { return read(); }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or OverflowException or IndexOutOfRangeException or NullReferenceException or KeyNotFoundException)
        {
            throw new DamagedFileException(path, e);
        }
    }
}
