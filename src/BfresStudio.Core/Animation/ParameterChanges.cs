namespace BfresStudio;

/// <summary>The words that turn the shader parameters of a prepared model's materials into those the materials hold now.</summary>
/// <remarks>
/// Materials and parameters are found by name, and only the values that differ are written, so a renderer takes a changed parameter without preparing the model again. A material or parameter the
/// prepared model lacks, or one that holds another number of values, is left out.
/// </remarks>
public static class ParameterChanges
{
    public static List<NamedWrite> Between(IReadOnlyList<MaterialData> prepared, IReadOnlyList<MaterialData> now)
    {
        Dictionary<string, MaterialData> before = new(StringComparer.Ordinal);
        foreach (MaterialData material in prepared) before.TryAdd(material.Name, material);
        List<NamedWrite> writes = [];
        foreach (MaterialData material in now)
        {
            if (!before.TryGetValue(material.Name, out MaterialData? was) || ReferenceEquals(was.Parameters, material.Parameters)) continue;
            Dictionary<string, MaterialSetting> held = new(StringComparer.Ordinal);
            foreach (MaterialSetting parameter in was.Parameters ?? []) held.TryAdd(parameter.Name, parameter);
            foreach (MaterialSetting parameter in material.Parameters ?? [])
            {
                if (!held.TryGetValue(parameter.Name, out MaterialSetting? old) || old.Kind != parameter.Kind || old.Count != parameter.Count) continue;
                for (int i = 0; i < parameter.Numbers.Count; i++)
                    if (parameter.Bits(i) != old.Bits(i)) writes.Add(new NamedWrite(material.Name, parameter.Name, i * 4, parameter.Bits(i)));
            }
        }

        return writes;
    }
}
