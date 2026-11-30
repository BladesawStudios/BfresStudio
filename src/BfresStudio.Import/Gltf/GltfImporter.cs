namespace BfresStudio.Import;

/// <summary>Reads the animations of a glTF file, as a GLB or as a text file, as clips for one model of a document.</summary>
/// <remarks>
/// Bones are found by their names and material and visibility values by the names of shape keys, so what <see cref="GltfExporter"/> writes reads back after another tool has saved it again. An animation
/// of the file gives a skeletal clip, a material clip and a visibility clip, as far as it does any of that, with a frame for every thirtieth of a second from its first time. A clip that bears the name
/// of one the game has is made to take its place: it keeps what that one loops, drives and stores, as far as the file does not say otherwise. An animation carries every value any of the file's drives, so a
/// material or visibility clip is made only where it takes one of that family's values from where the model has it, or where the game's holds them all there over as many frames.
/// </remarks>
public static class GltfImporter
{
    // Whether a file has any animation at all, which tells one meant for animations from one that only holds a model.
    public static bool HasAnimations(byte[] bytes) => GltfFile.Read(bytes, null).List("animations").Count > 0;

    // like gives the clip of a name and family that the game already has, if any.
    public static AnimationImport Read(byte[] bytes, string path, ModelDocument document, int modelIndex, Func<string, ClipKind, AnimationClip?> like)
    {
        GltfScene scene = GltfScene.Read(GltfFile.Read(bytes, Path.GetDirectoryName(Path.GetFullPath(path))));
        ModelData model = document.Models[modelIndex];
        List<ImportedClip> clips = [];
        List<string> empty = [];
        HashSet<string> unknown = new(StringComparer.Ordinal);
        List<(string Name, ClipKind Family)> rested = [];
        // Every animation of a file can carry the values that any other of them drives.
        IEnumerable<AnimationClip> replaced = scene.Animations.Select(a => GltfTake.ClipName(a.Name))
            .SelectMany(n => new[] { like(n, ClipKind.Material), like(n, ClipKind.BoneVisibility) }).OfType<AnimationClip>();
        Dictionary<string, GltfValue> known = GltfValueMotion.Known(model, replaced);
        foreach (GltfAnimation animation in scene.Animations)
        {
            string name = GltfTake.ClipName(animation.Name);
            ImportedClip[] found = [.. Clips(scene, animation, document, model, like, name, known, unknown, rested).Where(f => clips.All(c => c.Clip.Name != name || c.Clip.Kind.Family() != f.Clip.Kind.Family()))];
            if (found.Length == 0) empty.Add(animation.Name);
            clips.AddRange(found);
        }

        List<string> notes = [];
        if (scene.Animations.Count == 0) notes.Add("The file has no animations.");
        if (empty.Count > 0) notes.Add($"Nothing to take from {Some(empty)}: {(empty.Count == 1 ? "it changes" : "they change")} nothing of this model.");
        if (unknown.Count > 0) notes.Add($"Shape keys that stand for no value of this model were left out: {Some(unknown)}.");
        string[] left = [.. rested.Where(r => clips.All(c => c.Clip.Name != r.Name || c.Clip.Kind.Family() != r.Family)).Select(r => r.Name).Distinct()];
        if (left.Length > 0) notes.Add($"The game's material or visibility animation is left as it is for {Some(left)}: the file keeps all its values as the model has them.");
        return new AnimationImport(clips, notes);
    }

    private static IEnumerable<ImportedClip> Clips(GltfScene scene, GltfAnimation animation, ModelDocument document, ModelData model, Func<string, ClipKind, AnimationClip?> like, string name,
        IReadOnlyDictionary<string, GltfValue> known, ISet<string> unknown, ICollection<(string, ClipKind)> rested)
    {
        if (animation.Channels.Count == 0) yield break;
        float start = animation.Channels.Min(c => c.Sampler.Times[0]);
        SkeletalClip? bones = like(name, ClipKind.Skeletal) as SkeletalClip;
        if (GltfBoneMotion.Read(scene, animation, model, bones, start) is { } motion && GltfSkeletalReader.Read(motion, model, bones, name) is { } skeletal)
            yield return new ImportedClip(skeletal, bones is not null, Missing(scene, animation, model, motion, bones));
        MaterialClip? materials = like(name, ClipKind.Material) as MaterialClip;
        VisibilityClip? visibility = like(name, ClipKind.BoneVisibility) as VisibilityClip;
        List<GltfSeries> series = GltfValueMotion.Read(scene, animation, model, known, start, unknown);
        if (series.Count == 0) yield break;
        // Whether the animation says something of one of the two families. Values it leaves resting say nothing unless the game's clip does the same; one that moves them is remembered.
        bool Says(ClipKind family, AnimationClip? game)
        {
            if (series.Any(s => (s.Value is GltfBoneShown) == (family == ClipKind.BoneVisibility) && s.Moves)) return true;
            if (game is null) return false;
            if (GltfCarrier.Rests(model, game)) return game.FrameCount == series.Max(s => s.Frames.Length) - 1;
            rested.Add((name, family));
            return false;
        }

        if (Says(ClipKind.Material, materials) && GltfMaterialReader.Materials(series, document, model, materials, name) is { } material) yield return new ImportedClip(material, materials is not null, []);
        if (Says(ClipKind.BoneVisibility, visibility) && GltfMaterialReader.Bones(series, visibility, name) is { } shown) yield return new ImportedClip(shown, visibility is not null, []);
    }

    // What the file moves that the model has no bone for, and what the clip being replaced moves that the file has no bone for.
    private static List<string> Missing(GltfScene scene, GltfAnimation animation, ModelData model, GltfBoneMotion motion, SkeletalClip? like)
    {
        List<string> notes = [];
        HashSet<string> own = [.. model.Skeleton.Select(b => b.Name)];
        string[] strange = [.. animation.Channels.Select(c => scene.Nodes[c.Node]).Where(n => n.Joint && !own.Contains(n.Name)).Select(n => n.Name).Distinct()];
        if (strange.Length > 0) notes.Add($"This model has no bone for {Some(strange)}.");
        string[] lost = [.. model.Skeleton.Select((bone, i) => (bone.Name, i)).Where(b => motion.Nodes[b.i] < 0 && like?.Tracks.Any(t => t.Bone == b.Name) == true).Select(b => b.Name)];
        if (lost.Length > 0) notes.Add($"The file has no bone {Some(lost)}, so the clip no longer moves {(lost.Length == 1 ? "it" : "them")}.");
        return notes;
    }

    private static string Some(IReadOnlyCollection<string> names) => string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" and {names.Count - 3} more" : "");
}
