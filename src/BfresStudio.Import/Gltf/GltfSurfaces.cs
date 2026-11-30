using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>The materials of a glTF file as an imported model holds them: each with its name and the pictures it names.</summary>
/// <remarks>They keep the file's order. A material named <c>Default</c> is added for meshes that name none.</remarks>
internal sealed class GltfSurfaces
{
    private readonly GltfFile _file;
    private readonly List<ImportedMaterial> _materials;
    private int? _default;

    public GltfSurfaces(GltfFile file)
    {
        _file = file;
        _materials = [.. file.List("materials").Select((m, i) => Material(m as JsonObject ?? [], i))];
    }

    public IReadOnlyList<ImportedMaterial> Materials => _materials;

    // The place of the material a mesh names, or of the one for meshes that name none.
    public int Of(int? named)
    {
        if (named is { } at && at >= 0 && at < _file.List("materials").Count) return at;
        if (_default is null)
        {
            _default = _materials.Count;
            _materials.Add(new ImportedMaterial { Name = "Default", Textures = new Dictionary<string, string>(), Embedded = new Dictionary<string, byte[]>() });
        }

        return _default.Value;
    }

    private ImportedMaterial Material(JsonObject material, int index)
    {
        Dictionary<string, string> textures = [];
        Dictionary<string, byte[]> embedded = [];
        foreach ((string slot, JsonNode? use) in new[] { ("DiffuseColor", material["pbrMetallicRoughness"]?["baseColorTexture"]), ("NormalMap", material["normalTexture"]), ("EmissiveColor", material["emissiveTexture"]) })
        {
            if (Picture(use) is not { } picture) continue;
            textures[slot] = picture["uri"]?.GetValue<string>() is { } uri && !uri.StartsWith("data:", StringComparison.Ordinal) ? Uri.UnescapeDataString(uri) : picture["name"]?.GetValue<string>() ?? slot;
            if (picture["bufferView"] is { } view) embedded[slot] = _file.Bytes(view.GetValue<int>());
        }

        return new ImportedMaterial { Name = material["name"]?.GetValue<string>() is { Length: > 0 } name ? name : $"Material {index}", Textures = textures, Embedded = embedded };
    }

    // The picture a material's use of a texture ends at, if it ends at one.
    private JsonObject? Picture(JsonNode? use)
    {
        JsonObject? Item(string list, JsonNode? index) => index?.GetValue<int>() is { } at && at >= 0 && at < _file.List(list).Count ? _file.List(list)[at] as JsonObject : null;
        return Item("images", Item("textures", use?["index"])?["source"]);
    }
}
