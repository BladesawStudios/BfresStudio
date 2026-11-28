using System.Numerics;

namespace BfresStudio;

/// <summary>The white spots a Tears of the Kingdom eye catches the light in.</summary>
/// <remarks>
/// An eye (<c>o_material_behave</c> 104) whose <c>o_texcoord_toon_spec_mapping</c> is 20 has them, spread by the matrix <c>o_texcoord_toon_spec_srt</c> numbers. One with a computed <c>o_albedo_color</c>, as people's eyes have,
/// shows two spots as strong as <c>p_const_value4</c>: the first sized and placed by <c>p_const_value0</c> and <c>p_const_value1</c>, the second by <c>p_const_value2</c> and <c>p_const_value3</c>.
/// One that takes its albedo from a slot, as animals' eyes do, shows the first spot alone, as strong as <c>p_const_value2</c>.
/// </remarks>
internal static class TotkGlint
{
    public static SurfaceGlint? Read(MaterialData material)
    {
        if (material.Option("o_material_behave", "0") != "104" || material.Option("o_texcoord_toon_spec_mapping", "0") != "20") return null;
        string name = $"p_tex_srt{material.Option("o_texcoord_toon_spec_srt", "")}";
        if (material.Param(name) is not { } matrix) return null;
        float Value(int number) => material.Param($"p_const_value{number}")?.X ?? 0;
        bool paired = !TotkSlots.IsSlot(material.Option("o_albedo_color", "0"));
        SurfaceSpot first = new(Value(0), Value(1));
        SurfaceSpot? second = paired ? new SurfaceSpot(Value(2), Value(3)) : null;
        // The matrix turns and scales the coordinates about their middle, and a mirrored eye does both.
        return new SurfaceGlint(new Vector2(matrix.X, matrix.Y), material.Turn(name), Value(paired ? 4 : 2), first, second);
    }
}
