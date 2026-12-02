namespace BfresStudio;

/// <summary>The shader options a material is wanted to have set, each to a value.</summary>
/// <remarks>A kind is accepted when every held option is set to its value on it; an option a kind leaves at its default is not set, so it matches nothing. With nothing held every kind is accepted. <see cref="Key"/> is different whenever what is held is.</remarks>
public sealed class OptionFilter
{
    private readonly List<(string Name, string Value)> _held = [];

    public bool IsEmpty => _held.Count == 0;

    public IReadOnlyList<(string Name, string Value)> Held => _held;

    public string Key => string.Join(';', _held.Select(h => $"{h.Name}={h.Value}"));

    // Asking an option again changes its value.
    public void Set(string name, string value)
    {
        _held.RemoveAll(h => h.Name == name);
        _held.Add((name, value));
    }

    public void Remove(string name) => _held.RemoveAll(h => h.Name == name);

    public void Clear() => _held.Clear();

    public bool Accepts(MaterialKind kind) => _held.All(h => kind.Options.TryGetValue(h.Name, out string? value) && value == h.Value);
}
