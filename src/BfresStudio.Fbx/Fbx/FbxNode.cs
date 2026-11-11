namespace BfresStudio.Fbx;

/// <summary>One record of an FBX file: a name, a list of values and the records inside it.</summary>
/// <remarks>
/// A value is a long, int, short, double, float, bool, string or byte array, or an array of numbers; the binary and the text forms of the format both read into this, so what reads the tree does not know which it was.
/// The accessors convert numbers between types, since a file may write a count as an int or a long.
/// </remarks>
internal sealed class FbxNode(string name)
{
    public string Name { get; } = name;

    public List<object> Values { get; } = [];

    public List<FbxNode> Children { get; } = [];

    public FbxNode? Child(string name) => Children.FirstOrDefault(c => c.Name == name);

    public IEnumerable<FbxNode> ChildrenNamed(string name) => Children.Where(c => c.Name == name);

    public long Long(int index, long fallback = 0) => index < Values.Count ? ToLong(Values[index]) ?? fallback : fallback;

    public double Double(int index, double fallback = 0) => index < Values.Count ? ToDouble(Values[index]) ?? fallback : fallback;

    public string String(int index, string fallback = "") => index < Values.Count && Values[index] is string s ? s : fallback;

    // The numbers of the value at index as doubles, whether it is an array or a single number; empty when it is neither.
    public double[] Doubles(int index = 0)
    {
        if (index >= Values.Count) return [];
        return Values[index] switch
        {
            double[] d => d,
            float[] f => [.. f.Select(x => (double)x)],
            long[] l => [.. l.Select(x => (double)x)],
            int[] i => [.. i.Select(x => (double)x)],
            { } single when ToDouble(single) is { } v => [v],
            _ => [],
        };
    }

    public int[] Ints(int index = 0)
    {
        if (index >= Values.Count) return [];
        return Values[index] switch
        {
            int[] i => i,
            long[] l => [.. l.Select(x => (int)x)],
            double[] d => [.. d.Select(x => (int)x)],
            float[] f => [.. f.Select(x => (int)x)],
            { } single when ToLong(single) is { } v => [(int)v],
            _ => [],
        };
    }

    // The first name of a node as the file writes it, "Name\0\x01Class": the part before the separator.
    public static string ObjectName(string full)
    {
        int at = full.IndexOf("\0\u0001", StringComparison.Ordinal);
        if (at >= 0) return full[..at];

        // The text form writes "Class::Name".
        int colons = full.IndexOf("::", StringComparison.Ordinal);
        return colons >= 0 ? full[(colons + 2)..] : full;
    }

    private static long? ToLong(object value) => value switch
    {
        long l => l,
        int i => i,
        short s => s,
        byte b => b,
        bool flag => flag ? 1 : 0,
        double d => (long)d,
        float f => (long)f,
        _ => null,
    };

    private static double? ToDouble(object value) => value switch
    {
        double d => d,
        float f => f,
        long l => l,
        int i => i,
        short s => s,
        byte b => b,
        bool flag => flag ? 1 : 0,
        _ => null,
    };
}
