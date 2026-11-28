namespace BfresStudio;

/// <summary>The textures a material is wanted to take: for each type of sampler, at least a number of layers, none at all, or no preference.</summary>
/// <remarks>A type with no preference is not held. A material is accepted when every held type is satisfied by its sampler names; with nothing held every material is accepted. <see cref="Key"/> is different whenever what is held is.</remarks>
public sealed class SamplerFilter
{
    private readonly Dictionary<SamplerType, int> _wanted = [];

    public bool IsEmpty => _wanted.Count == 0;

    public string Key => string.Join(';', _wanted.Select(w => $"{w.Key.Name}={w.Value}").Order(StringComparer.Ordinal));

    // The layers wanted of the type: 0 for none of it, null when there is no preference.
    public int? Wanted(SamplerType type) => _wanted.TryGetValue(type, out int layers) ? layers : null;

    // Asking again for what is already asked lets the type go.
    public void Toggle(SamplerType type, int layers)
    {
        if (Wanted(type) == layers) _wanted.Remove(type);
        else _wanted[type] = layers;
    }

    public void Clear() => _wanted.Clear();

    public bool Accepts(IReadOnlyList<string> samplers) => _wanted.All(w => w.Value == 0 ? w.Key.LayersIn(samplers) == 0 : w.Key.LayersIn(samplers) >= w.Value);
}
