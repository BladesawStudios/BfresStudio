using System.Numerics;

namespace BfresStudio;

/// <summary>The white spots a Tears of the Kingdom eye catches the light in.</summary>
/// <remarks>
/// Only eyes (<c>o_material_behave</c> 104) with <c>o_texcoord_toon_spec_mapping</c> 20, spread by matrix <c>o_texcoord_toon_spec_srt</c>. A computed albedo (people) shows two spots of strength
/// <c>p_const_value4</c>, sized and placed by values 0 and 1, then 2 and 3. A slot albedo (animals) shows the first alone, with strength <c>p_const_value2</c>.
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
        // Rotated and scaled about the middle; a mirrored eye does both.
        return new SurfaceGlint(new Vector2(matrix.X, matrix.Y), material.Turn(name), Value(paired ? 4 : 2), first, second);
    }
}
