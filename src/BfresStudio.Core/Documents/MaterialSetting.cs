namespace BfresStudio;

/// <summary>What a material setting holds: numbers of one sort, a texture matrix, or words.</summary>
/// <remarks>A <see cref="TextureMatrix"/> is its mode, scale X and Y, rotation, and shift X and Y; a seventh number that some carry is not shown.</remarks>
public enum MaterialSettingKind
{
    Float,
    Int,
    UInt,
    Bool,
    TextureMatrix,
    Text,
}

/// <summary>One shader parameter or render info of a material: its name and what it holds.</summary>
/// <remarks>
/// <see cref="Words"/> holds the values of a <see cref="MaterialSettingKind.Text"/> setting and <see cref="Numbers"/> those of every other; the other list is empty. A setting cannot gain or lose
/// values: a file lays its values out by how many there are.
/// </remarks>
public sealed record MaterialSetting(string Name, MaterialSettingKind Kind, IReadOnlyList<double> Numbers, IReadOnlyList<string> Words)
{
    private static readonly string[] MatrixLabels = ["Mode", "Scale X", "Scale Y", "Rotation", "Shift X", "Shift Y"];

    public int Count => Kind == MaterialSettingKind.Text ? Words.Count : Numbers.Count;

    // How many of the values an editor shows.
    public int Shown => Kind == MaterialSettingKind.TextureMatrix ? Math.Min(Count, MatrixLabels.Length) : Count;

    // Three or four floats named for a colour, which an editor can pick as one.
    public bool IsColour => Kind == MaterialSettingKind.Float && Count is 3 or 4 && Name.Contains("color", StringComparison.OrdinalIgnoreCase);

    // What one value of a setting that holds several is called.
    public string Label(int component) => Kind == MaterialSettingKind.TextureMatrix && component < MatrixLabels.Length ? MatrixLabels[component]
        : Count is > 1 and <= 4 && component < 4 ? "XYZW"[component].ToString() : (component + 1).ToString();

    public bool Holds(MaterialSetting other) => Kind == other.Kind && Numbers.SequenceEqual(other.Numbers) && Words.SequenceEqual(other.Words);

    // A texture matrix starts with its mode, a whole number, and a seventh word it may end with is one too.
    public static bool IsWhole(MaterialSettingKind kind, int component) => kind != MaterialSettingKind.Float && (kind != MaterialSettingKind.TextureMatrix || component is 0 or >= 6);

    // The four bytes a shader parameter holds for one of its numbers.
    public uint Bits(int component)
    {
        if (!IsWhole(Kind, component)) return BitConverter.SingleToUInt32Bits((float)Numbers[component]);
        return Kind == MaterialSettingKind.UInt ? (uint)Numbers[component] : unchecked((uint)(int)Numbers[component]);
    }
}
