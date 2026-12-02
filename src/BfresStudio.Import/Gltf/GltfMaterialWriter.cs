using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Writes a model's materials into a glTF file, as the game's shader draws them where the game is known.</summary>
/// <remarks>
/// The materials keep their names and their order. With textures, a material of a game <see cref="GameSurfaces"/> reads gets its slots from <see cref="GltfSurfaceSlots"/>; any other has the colour texture the textured
/// view would show. Alpha is the material's own. Without textures a material is its name and alpha alone.
/// </remarks>
internal static class GltfMaterialWriter
{
    public static void Write(GltfBuilder builder, JsonObject root, ModelDocument document, ModelData model, bool textures, TextureGame? game = null)
    {
        if (model.Materials.Count == 0) return;
        JsonArray materials = [];
        GltfPictures pictures = new(builder, document);
        GltfSurfaceSlots slots = new(pictures);
        foreach (MaterialData material in model.Materials)
        {
            JsonObject pbr = new() { ["metallicFactor"] = 0f, ["roughnessFactor"] = 1f };
            JsonObject written = new() { ["name"] = material.Name, ["pbrMetallicRoughness"] = pbr };
            if (textures) Surface(written, pbr, material, game, pictures, slots);
            if (material.AlphaClip is { } clip) (written["alphaMode"], written["alphaCutoff"]) = ("MASK", Math.Clamp(clip.Reference, 0f, 1f));
            else if (material.Blend != MaterialBlend.Opaque) written["alphaMode"] = "BLEND";
            materials.Add(written);
        }

        root["materials"] = materials;
        if (pictures.Images.Count > 0) (root["images"], root["textures"]) = (pictures.Images, pictures.Textures);
        if (slots.Extensions.Count > 0) root["extensionsUsed"] = new JsonArray([.. slots.Extensions.Order().Select(e => (JsonNode)e)]);
    }

    private static void Surface(JsonObject written, JsonObject pbr, MaterialData material, TextureGame? game, GltfPictures pictures, GltfSurfaceSlots slots)
    {
        if (GameSurfaces.Read(game, material) is { } surface)
        {
            slots.Write(written, pbr, surface);
            return;
        }

        if (AlbedoPicker.Pick(material) is { } name && pictures.Texture(name, false) is { } texture) pbr["baseColorTexture"] = new JsonObject { ["index"] = texture };
    }
}
