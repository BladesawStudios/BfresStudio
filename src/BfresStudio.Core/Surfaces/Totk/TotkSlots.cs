using System.Numerics;

namespace BfresStudio;

/// <summary>The eight texture slots of a Tears of the Kingdom material, which its colour options number: which texture fills each and how it is laid on the shape.</summary>
/// <remarks>
/// The material's sampler assignments say which of its samplers fills a slot, and a slot whose <c>o_textureN_texcoord</c> is 1 is laid on by the second texture coordinates.
/// A channel option (10, 20, 30, 40) picks red, green, blue or alpha.
/// </remarks>
internal sealed class TotkSlots(MaterialData material)
{
    private static readonly string[] Samplers = ["_a0", "_s0", "_n0", "_e0", "_t0", "_a1", "_s1", "_n1"];

    public SurfaceMap? this[int slot] =>
        material.TextureOf(Filling(slot)) is { } texture ? new SurfaceMap(texture, Uv: UvOf(slot)) : null;

    // The slot a colour option names, for the values 0 to 7 that name one.
    public SurfaceMap? Selected(string code) => IsSlot(code) ? this[code[0] - '0'] : null;

    // The texture of one of the material's samplers, laid on as the first slot it fills is.
    public SurfaceMap? Bound(string sampler)
    {
        if (material.TextureOf(sampler) is not { } texture) return null;
        int slot = Enumerable.Range(0, Samplers.Length).FirstOrDefault(i => Filling(i) == sampler, -1);
        return new SurfaceMap(texture, Uv: slot < 0 ? 0 : UvOf(slot));
    }

    // The material's sampler that fills a slot.
    public string Filling(int slot) => material.SamplerFor(Samplers[slot]);

    // One of the material's own colours, <c>p_const_colorN</c>, which is white where the file has none.
    public Vector3 Colour(int number) => material.Param($"p_const_color{number}") is { } value ? new Vector3(value.X, value.Y, value.Z) : Vector3.One;

    public static bool IsSlot(string code) => code.Length == 1 && code[0] is >= '0' and <= '7';

    // 0 is what a channel option holds when nothing was chosen, and reads red.
    public static int? Channel(string code) => code switch { "0" or "10" => 0, "20" => 1, "30" => 2, "40" => 3, _ => null };

    private int UvOf(int slot) => material.Option($"o_texture{slot}_texcoord", "0") == "1" ? 1 : 0;
}
