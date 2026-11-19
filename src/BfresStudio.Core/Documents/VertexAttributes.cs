namespace BfresStudio;

/// <summary>Which vertex attributes the studio gives an object when a material that reads them is put on it.</summary>
/// <remarks>
/// The skin attributes (<c>_i0</c>, <c>_w0</c>, <c>_i1</c>, <c>_w1</c>) are not made: the skin count says which of them an object has (<see cref="SkinFit"/>). The others are made from what the object has:
/// a tangent and a bitangent (<c>_t0</c>, <c>_b0</c>) from its positions, normals and first texture coordinates, a white vertex colour (<c>_c0</c>, <c>_c1</c>, ...) and another set of texture coordinates (<c>_u1</c>, ...) as a copy of the first.
/// </remarks>
public static class VertexAttributes
{
    public static bool IsSkin(string name) => name.Length == 3 && name[0] == '_' && name[1] is 'i' or 'w' && char.IsDigit(name[2]);

    public static bool CanMake(string name) => name is "_t0" or "_b0" || name.Length == 3 && name[0] == '_' && char.IsDigit(name[2]) && (name[1] == 'c' || name[1] == 'u' && name[2] != '0');

    /// <summary>Whether an object with these attributes can be given everything a material reads: each is there, is made, or is covered by the skin count.</summary>
    public static bool Satisfied(IEnumerable<string> read, IReadOnlyCollection<string> have) => read.All(a => have.Contains(a) || IsSkin(a) || CanMake(a));

    /// <summary>The attributes that would be made for an object that has these.</summary>
    public static IReadOnlyList<string> Missing(IEnumerable<string> read, IReadOnlyCollection<string> have) => [.. read.Where(a => !have.Contains(a) && !IsSkin(a) && CanMake(a))];
}
