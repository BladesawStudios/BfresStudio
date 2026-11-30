using System.Numerics;

namespace BfresStudio;

/// <summary>The number a material itself gives at a byte of one of its shader parameters, and what the numbers of a parameter are called.</summary>
/// <remarks>A texture matrix is its mode, scale, turn and shift, and any other parameter the four numbers of a vector.</remarks>
public static class MaterialValues
{
    private static readonly (int Offset, string Name)[] Matrix = [(0, "Mode"), (4, "ScaleX"), (8, "ScaleY"), (12, "Rotation"), (16, "ShiftX"), (20, "ShiftY")];
    private static readonly (int Offset, string Name)[] Vector = [(0, "X"), (4, "Y"), (8, "Z"), (12, "W")];

    public static string Field(bool matrix, int offset) => (matrix ? Matrix : Vector).FirstOrDefault(f => f.Offset == offset).Name ?? $"+{offset}";

    // The byte a field's name stands for and whether it belongs to a texture matrix, or null for a word that names no field.
    public static (int Offset, bool Matrix)? At(string field)
    {
        foreach ((int offset, string name) in Matrix)
            if (name == field) return (offset, true);
        foreach ((int offset, string name) in Vector)
            if (name == field) return (offset, false);
        return field.StartsWith('+') && int.TryParse(field.AsSpan(1), out int at) ? (at, false) : null;
    }

    public static float Of(MaterialData material, string param, bool matrix, int offset)
    {
        Vector4 value = material.Params?.FirstOrDefault(p => p.Key == param).Value ?? Vector4.Zero;
        if (!matrix) return offset switch { 0 => value.X, 4 => value.Y, 8 => value.Z, 12 => value.W, _ => 0f };
        return offset switch
        {
            0 => material.Modes?.FirstOrDefault(p => p.Key == param).Value ?? 0,
            4 => value.X, 8 => value.Y,
            12 => material.Turns?.FirstOrDefault(p => p.Key == param).Value ?? 0f,
            16 => value.Z, 20 => value.W,
            _ => 0f,
        };
    }
}
