namespace BfresStudio.Import;

/// <summary>Reads the animations of a glTF file, as a GLB or as a text file, as clips for one model of a document.</summary>
/// <remarks>
/// Bones are found by name and material and visibility values by shape key name, so <see cref="GltfExporter"/>'s output reads back after other tools re-save it. Each animation gives up to a skeletal,
/// a material and a visibility clip, resampled to the game's frame rate. A clip named like a game clip replaces it, keeping whatever the file doesn't change (<see cref="GltfOriginal"/>), and is
/// marked unchanged if that's everything. Material and visibility clips are only made where something differs from the model or the game's clip.
/// </remarks>
public static class GltfImporter
{
    // Tells animation files from model-only ones.
    public static bool HasAnimations(byte[] bytes, string path) => GltfReading.Of(path, () => GltfFile.Read(bytes, null).List("animations").Count > 0);

    // Told by node names, else the preferred one.
    public static int ModelOf(byte[] bytes, string path, ModelDocument document, int preferred) => GltfReading.Of(path, () =>
    {
        GltfFile file = GltfFile.Read(bytes, Path.GetDirectoryName(Path.GetFullPath(path)));
        return ModelMatch.Best(document, GltfScene.Hierarchy(file).Select(n => n.Name).ToHashSet(StringComparer.Ordinal), preferred);
    });

    // like returns the game's clip of the same name and family, if any.
    public static AnimationImport Read(byte[] bytes, string path, ModelDocument document, int modelIndex, Func<string, ClipKind, AnimationClip?> like) =>
        GltfReading.Of(path, () => Import(bytes, path, document, modelIndex, like));

    private static AnimationImport Import(byte[] bytes, string path, ModelDocument document, int modelIndex, Func<string, ClipKind, AnimationClip?> like)
    {
        GltfScene scene = GltfScene.Read(GltfFile.Read(bytes, Path.GetDirectoryName(Path.GetFullPath(path))));
        ModelData model = document.Models[modelIndex];
        List<ImportedClip> clips = [];
        List<string> empty = [];
        HashSet<string> unknown = new(StringComparer.Ordinal);
        List<(string Name, ClipKind Family)> rested = [];
        // Any animation may carry values another one drives.
        IEnumerable<AnimationClip> replaced = scene.Animations.Select(a => GltfTake.ClipName(a.Name))
            .SelectMany(n => new[] { like(n, ClipKind.Material), like(n, ClipKind.BoneVisibility) }).OfType<AnimationClip>();
        Dictionary<string, GltfValue> known = GltfValueMotion.Known(model, replaced);
        foreach (GltfAnimation animation in scene.Animations)
        {
            string name = GltfTake.ClipName(animation.Name);
            ImportedClip[] found = [.. Clips(scene, animation, document, modelIndex, like, name, known, unknown, rested).Where(f => clips.All(c => c.Clip.Name != name || c.Clip.Kind.Family() != f.Clip.Kind.Family()))];
            if (found.Length == 0) empty.Add(animation.Name);
            clips.AddRange(found);
        }

        List<string> notes = [];
        if (scene.Animations.Count == 0) notes.Add("The file has no animations.");
        if (empty.Count > 0) notes.Add($"Nothing to take from {GltfExporter.Some(empty)}: {(empty.Count == 1 ? "it changes" : "they change")} nothing of this model.");
        if (unknown.Count > 0) notes.Add($"Shape keys that stand for no value of this model were left out: {GltfExporter.Some(unknown)}.");
        string[] left = [.. rested.Where(r => clips.All(c => c.Clip.Name != r.Name || c.Clip.Kind.Family() != r.Family)).Select(r => r.Name).Distinct()];
        if (left.Length > 0) notes.Add($"The game's material or visibility animation is left as it is for {GltfExporter.Some(left)}: the file keeps all its values as the model has them.");
        return new AnimationImport(clips, notes);
    }

    private static IEnumerable<ImportedClip> Clips(GltfScene scene, GltfAnimation animation, ModelDocument document, int modelIndex, Func<string, ClipKind, AnimationClip?> like, string name,
        IReadOnlyDictionary<string, GltfValue> known, ISet<string> unknown, ICollection<(string, ClipKind)> rested)
    {
        if (animation.Channels.Count == 0) yield break;
        ModelData model = document.Models[modelIndex];
        float start = animation.Channels.Min(c => c.Sampler.Times[0]), rate = document.FramesPerSecond;
        GltfOriginal? Original(AnimationClip? game) => game is null ? null : GltfOriginal.Of(document, modelIndex, game, known);

        SkeletalClip? bones = like(name, ClipKind.Skeletal) as SkeletalClip;
        if (GltfBoneMotion.Read(scene, animation, model, bones, start) is { } file)
        {
            GltfTimeline timeline = new(file.Keys, rate);
            float[] seconds = GltfTimeline.Seconds(timeline.Count(bones?.FrameCount + 1), rate);
            GltfOriginal? was = Original(bones);
            GltfBoneMotion motion = was?.Mend(file, timeline, seconds) ?? file.With(file.At(seconds));
            if (was?.SameBones(motion) == true) yield return Kept(bones!);
            else if (GltfSkeletalReader.Read(motion, model, bones, name, bone => was?.Same(motion, bone) == true) is { } skeletal)
                yield return new ImportedClip(skeletal, bones is not null, Missing(scene, animation, model, motion, bones));
        }

        float[] keys = GltfValueMotion.Keys(scene, animation, start);
        if (keys.Length == 0) yield break;
        GltfTimeline driven = new(keys, rate);
        foreach (ClipKind family in new[] { ClipKind.Material, ClipKind.BoneVisibility })
        {
            AnimationClip? game = like(name, family);
            int count = driven.Count(game?.FrameCount + 1);
            List<GltfSeries> At(IReadOnlyList<float> seconds) => [.. GltfValueMotion.Read(scene, animation, model, known, start, seconds, unknown).Where(s => Of(s.Value, family))];
            List<GltfSeries> series = At(GltfTimeline.Seconds(count, rate));
            GltfOriginal? was = Original(game);
            was?.Mend(series, driven, At(driven.Moments));
            if (was?.SameValues(series, family) == true) yield return Kept(game!);
            else if (Says(model, series, game, count, () => rested.Add((name, family))) && Values(series, document, model, family, game, name, was) is { } made)
                yield return new ImportedClip(made, game is not null, []);
        }
    }

    private static ImportedClip Kept(AnimationClip game) => new(game, true, []) { Unchanged = true };

    private static bool Of(GltfValue value, ClipKind family) => (value is GltfBoneShown) == (family == ClipKind.BoneVisibility);

    // Resting values say nothing unless the game's clip rests over the same length. rest reports where they differ from the game's.
    private static bool Says(ModelData model, List<GltfSeries> series, AnimationClip? game, int count, Action rest)
    {
        if (series.Any(s => s.Moves)) return true;
        if (game is null) return false;
        if (GltfCarrier.Rests(model, game)) return game.FrameCount == count - 1;
        rest();
        return false;
    }

    private static AnimationClip? Values(List<GltfSeries> series, ModelDocument document, ModelData model, ClipKind family, AnimationClip? game, string name, GltfOriginal? was) => family == ClipKind.Material
        ? GltfMaterialReader.Materials(series, document, model, game as MaterialClip, name, named => was?.SameValues(series, v => GltfValue.MaterialOf(v) == named) == true)
        : GltfMaterialReader.Bones(series, game as VisibilityClip, name, bone => was?.SameValues(series, v => v is GltfBoneShown b && b.Bone == bone) == true);

    // Bones either side moves that the other lacks.
    private static List<string> Missing(GltfScene scene, GltfAnimation animation, ModelData model, GltfBoneMotion motion, SkeletalClip? like)
    {
        List<string> notes = [];
        HashSet<string> own = [.. model.Skeleton.Select(b => b.Name)];
        string[] strange = [.. animation.Channels.Select(c => scene.Nodes[c.Node]).Where(n => n.Joint && !own.Contains(n.Name)).Select(n => n.Name).Distinct()];
        if (strange.Length > 0) notes.Add($"This model has no bone for {GltfExporter.Some(strange)}.");
        string[] lost = [.. model.Skeleton.Select((bone, i) => (bone.Name, i)).Where(b => motion.Nodes[b.i] < 0 && like?.Tracks.Any(t => t.Bone == b.Name) == true).Select(b => b.Name)];
        if (lost.Length > 0) notes.Add($"The file has no bone {GltfExporter.Some(lost)}, so the clip no longer moves {(lost.Length == 1 ? "it" : "them")}.");
        return notes;
    }
}
