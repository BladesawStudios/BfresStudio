
namespace BfresStudio.Fbx;

/// <summary>Reads the materials of an FBX file: each one's name and the textures its slots name, by file name or by the bytes the file carries.</summary>
/// <remarks>
/// A texture is connected to a material as the value of one of its properties (<c>DiffuseColor</c>, <c>NormalMap</c>), and a texture may be connected to a video object that holds the picture itself when the
/// exporter embedded it. The relative file name is preferred to the absolute one, since the file is read on a machine that did not make it.
/// </remarks>
internal sealed class FbxMaterialReader(FbxScene scene)
{
    private readonly Dictionary<long, int> _indexOf = [];
    private readonly List<ImportedMaterial> _materials = [];

    public IReadOnlyList<ImportedMaterial> Materials => _materials;

    // The number a material has in the result, read when first asked for.
    public int IndexOf(FbxObject material)
    {
        if (_indexOf.TryGetValue(material.Id, out int known)) return known;

        Dictionary<string, string> textures = [];
        Dictionary<string, byte[]> embedded = [];
        foreach ((string slot, FbxObject texture) in scene.PropertyChildren(material.Id).Where(p => p.Object.Kind == "Texture"))
        {
            string file = FileName(texture);
            if (file.Length > 0) textures[slot] = file;
            if (scene.ChildrenOf(texture.Id, "Video").Select(v => v.Node.Child("Content")?.Values.OfType<byte[]>().FirstOrDefault()).FirstOrDefault(c => c is { Length: > 0 }) is { } bytes)
                embedded[slot] = bytes;
        }

        _materials.Add(new ImportedMaterial { Name = material.Name, Textures = textures, Embedded = embedded });
        return _indexOf[material.Id] = _materials.Count - 1;
    }

    // A material for a mesh that names none, made once.
    public int Default()
    {
        int at = _materials.FindIndex(m => m.Name == "Default");
        if (at >= 0) return at;

        _materials.Add(new ImportedMaterial { Name = "Default", Textures = new Dictionary<string, string>(), Embedded = new Dictionary<string, byte[]>() });
        return _materials.Count - 1;
    }

    private static string FileName(FbxObject texture)
    {
        string relative = texture.Node.Child("RelativeFilename")?.String(0) ?? "", absolute = texture.Node.Child("FileName")?.String(0) ?? "";
        return relative.Length > 0 ? relative : absolute;
    }
}
