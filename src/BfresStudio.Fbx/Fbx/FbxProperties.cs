using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>The named properties of an FBX object or of its global settings: <c>P: "Lcl Translation", "Lcl Translation", "", "A", x, y, z</c>.</summary>
/// <remarks>A property's values are what follows its name, type, label and flags; a name that is missing reads as the default the caller gives.</remarks>
internal sealed class FbxProperties
{
    private readonly Dictionary<string, FbxNode> _byName = new(StringComparer.Ordinal);

    public FbxProperties(FbxNode? properties)
    {
        foreach (FbxNode p in properties?.ChildrenNamed("P") ?? [])
            if (p.Values.Count >= 4) _byName[p.String(0)] = p;
    }

    public bool Has(string name) => _byName.ContainsKey(name);

    public double Number(string name, double fallback = 0) => _byName.TryGetValue(name, out FbxNode? p) ? p.Double(4, fallback) : fallback;

    public int Int(string name, int fallback = 0) => (int)Math.Round(Number(name, fallback));

    public Vector3 Vector(string name, Vector3 fallback) =>
        _byName.TryGetValue(name, out FbxNode? p) && p.Values.Count >= 7 ? new Vector3((float)p.Double(4), (float)p.Double(5), (float)p.Double(6)) : fallback;
}
