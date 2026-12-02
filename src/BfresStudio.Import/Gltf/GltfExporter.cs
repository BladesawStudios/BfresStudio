using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>A written glTF file: its bytes, how many animations it holds, and what could not be written as the game has it.</summary>
/// <remarks>Each note is a sentence for the user.</remarks>
public sealed record GltfExport(byte[] Bytes, int Animations, IReadOnlyList<string> Notes);

/// <summary>Writes one model of a document and clips for it as a GLB, a glTF 2.0 file in one piece, which Blender and other tools read as it is.</summary>
/// <remarks>
/// The file holds the skeleton, the skinned meshes, the materials with their colour textures and one animation for each clip (clips of one name and length share one). Bone animation is glTF's own;
/// material values, texture changes and visibility are shape keys of an object called <c>Material Values</c>. <see cref="GltfImporter"/> reads the animations back.
/// </remarks>
public static class GltfExporter
{
    public static GltfExport Write(ModelDocument document, int modelIndex, IReadOnlyList<AnimationClip> clips, bool textures = true, TextureGame? game = null)
    {
        ModelData model = document.Models[modelIndex];
        GltfBuilder builder = new();
        JsonObject root = new() { ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "BfresStudio" } };
        (JsonArray nodes, JsonArray roots) = GltfModelWriter.Write(builder, root, model);
        GltfMaterialWriter.Write(builder, root, document, model, textures, game);
        GltfCarrier carrier = new(model, clips);
        int? carrierNode = carrier.Write(builder, root, nodes, roots);
        GltfAnimationWriter writer = new(builder, model, carrier, carrierNode, document.FramesPerSecond);
        JsonArray animations = [];
        List<string> notes = [], still = [];
        foreach (GltfTake take in GltfTake.Of(clips))
            if (writer.Write(take) is { } animation) animations.Add(animation);
            else still.Add(take.Name);
        if (still.Count > 0) notes.Add($"Left out {Some(still)}: nothing in this model is moved by {(still.Count == 1 ? "it" : "them")}.");
        if (writer.Inexact.Count > 0) notes.Add($"The scale of {Some(writer.Inexact)} is only close: a parent is stretched unevenly, which glTF cannot undo.");
        int unread = clips.Sum(c => c.Unread);
        if (unread > 0) notes.Add($"Left out {Words.Count(unread, "curve")} the studio cannot read.");
        if (nodes.Count > 0) root["nodes"] = nodes;
        root["scenes"] = new JsonArray(new JsonObject { ["nodes"] = roots });
        root["scene"] = 0;
        if (animations.Count > 0) root["animations"] = animations;
        return new GltfExport(builder.Glb(root), animations.Count, notes);
    }

    internal static string Some(IReadOnlyCollection<string> names) => string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" and {names.Count - 3} more" : "");
}
