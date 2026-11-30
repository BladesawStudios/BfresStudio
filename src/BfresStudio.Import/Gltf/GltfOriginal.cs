using System.Numerics;

namespace BfresStudio.Import;

/// <summary>What exporting one of the game's clips with the model reads back as, which tells what of it an animation of a picked file changes.</summary>
/// <remarks>
/// The clip is written and read by the same code the picked file's animation is, so whatever glTF cannot hold exactly falls on both alike. Differences too small to see, which storing floats and another
/// tool's own arithmetic leave behind, count as none; more of it is allowed in the place of a bone that stands farther from the middle of the model. The file is held against the clip at the moments it
/// keys, and where it does the same there, its frames are made the clip's own (<see cref="GltfTimeline"/>), whatever rate the file was saved at.
/// </remarks>
internal sealed class GltfOriginal
{
    // Late is the part of a frame a time stored as a float may be off by, which moves a value by that part of what it changes in a frame.
    private const float Placed = 2e-4f, Far = 2e-6f, Scaled = 5e-5f, Turned = 2e-4f, Late = 1e-3f;
    // How long after a moment a value that jumps may jump and still count as having done so at it.
    private const float Instant = 1e-4f;

    private readonly ModelData _model;
    private readonly GltfBoneMotion? _motion;
    private readonly Dictionary<GltfValue, GltfSeries> _values;
    private readonly float _rate;

    private GltfOriginal(ModelData model, float rate, GltfBoneMotion? motion, IReadOnlyList<GltfSeries> values)
    {
        (_model, _rate, _motion) = (model, rate, motion);
        _values = values.ToDictionary(v => v.Value);
    }

    // Null where the export holds no animation, as where the clip moves nothing of the model.
    public static GltfOriginal? Of(ModelDocument document, int modelIndex, AnimationClip clip, IReadOnlyDictionary<string, GltfValue> known)
    {
        ModelData model = document.Models[modelIndex];
        // The model's meshes have nothing to say of an animation, and take long to write.
        ModelDocument bare = document with { Models = [.. document.Models.Select((m, i) => i == modelIndex ? m with { Shapes = [] } : m)] };
        GltfScene scene = GltfScene.Read(GltfFile.Read(GltfExporter.Write(bare, modelIndex, [clip], textures: false).Bytes, null));
        if (scene.Animations is not [var animation, ..] || animation.Channels.Count == 0) return null;
        float start = animation.Channels.Min(c => c.Sampler.Times[0]);
        float[] frames = GltfTimeline.Seconds(clip.FrameCount + 1, document.FramesPerSecond);
        GltfBoneMotion? motion = clip is SkeletalClip bones ? GltfBoneMotion.Read(scene, animation, model, bones, start) : null;
        List<GltfSeries> values = clip is SkeletalClip ? [] : GltfValueMotion.Read(scene, animation, model, known, start, frames, new HashSet<string>());
        return new GltfOriginal(model, document.FramesPerSecond, motion?.With(motion.At(frames)), values);
    }

    // The file's bones at the game's frames, the clip's own wherever the file does what the clip does at the moments it keys.
    public GltfBoneMotion Mend(GltfBoneMotion file, GltfTimeline timeline, float[] seconds)
    {
        BonePose[]?[] frames = file.At(seconds);
        if (_motion is null) return file.With(frames);
        BonePose[]?[] there = file.At(timeline.Moments), was = _motion.At(timeline.Moments), straight = _motion.Straight.At(timeline.Moments);
        for (int b = 0; b < frames.Length; b++)
        {
            if (frames[b] is not { } own || _motion.Frames[b] is not { } game || there[b] is not { } held || was[b] is not { } even || straight[b] is not { } direct) continue;
            // Between two keys a tool may have turned either way.
            bool[] kept = timeline.Kept([.. Alike(b, even, held).Zip(Alike(b, direct, held), (a, d) => a || d)], own.Length, game.Length);
            for (int f = 0; f < own.Length; f++)
                if (kept[f]) own[f] = game[f];
        }

        return file.With(frames);
    }

    // Makes the file's values, read at the game's frames, the clip's own wherever the file does what the clip does at the moments it keys, which there holds.
    public void Mend(IReadOnlyList<GltfSeries> series, GltfTimeline timeline, IReadOnlyList<GltfSeries> there)
    {
        Dictionary<GltfValue, GltfSeries> held = there.ToDictionary(s => s.Value);
        foreach (GltfSeries own in series)
        {
            if (!_values.TryGetValue(own.Value, out GltfSeries? game)) continue;
            bool[] kept = timeline.Kept(Alike(held[own.Value], game, timeline.Moments), own.Frames.Length, game.Frames.Length);
            for (int f = 0; f < own.Frames.Length; f++)
                if (kept[f]) own.Frames[f] = game.Frames[f];
        }
    }

    // Whether the file puts a bone where the game's clip does at every frame.
    public bool Same(GltfBoneMotion motion, int bone)
    {
        if (_motion?.Frames[bone] is not { } was) return motion.Frames[bone] is null;
        return motion.Frames[bone] is { } now && now.Length == was.Length && Alike(bone, was, now).All(a => a);
    }

    // Of each time, whether a bone is where it was.
    private bool[] Alike(int bone, BonePose[] was, BonePose[] now)
    {
        Matrix4x4[] turned = [.. was.Select(Linear)];
        float placed = Placed + Far * _model.Skeleton[bone].Head.Length();
        bool[] alike = new bool[was.Length];
        for (int f = 0; f < was.Length; f++)
        {
            int before = Math.Max(f - 1, 0), after = Math.Min(f + 1, was.Length - 1);
            float travel = MathF.Max(Vector3.Distance(was[f].Position, was[before].Position), Vector3.Distance(was[f].Position, was[after].Position));
            Matrix4x4 held = Linear(now[f]);
            alike[f] = Vector3.Distance(was[f].Position, now[f].Position) <= placed + Late * travel && Enumerable.Range(0, 3).All(axis =>
            {
                Vector3 wanted = Row(turned[f], axis);
                float swing = MathF.Max(Vector3.Distance(wanted, Row(turned[before], axis)), Vector3.Distance(wanted, Row(turned[after], axis)));
                return Vector3.Distance(wanted, Row(held, axis)) <= Scaled + Turned * wanted.Length() + Late * swing;
            });
        }

        return alike;
    }

    // A bone's scale and rotation as one, since a file may split them between the two otherwise than the game does, as with a scale below zero.
    private static Matrix4x4 Linear(BonePose pose) => Matrix4x4.CreateScale(pose.Scale) * Matrix4x4.CreateFromQuaternion(pose.Rotation.Quaternion);

    private static Vector3 Row(Matrix4x4 m, int axis) => axis switch { 0 => new(m.M11, m.M12, m.M13), 1 => new(m.M21, m.M22, m.M23), _ => new(m.M31, m.M32, m.M33) };

    public bool SameBones(GltfBoneMotion motion) => _motion is not null && Enumerable.Range(0, motion.Frames.Length).All(b => Same(motion, b));

    // Whether the file takes every value the game's clip drives of those picked through the same course, and moves none of those picked besides.
    public bool SameValues(IReadOnlyList<GltfSeries> series, Func<GltfValue, bool> picked)
    {
        Dictionary<GltfValue, GltfSeries> now = series.Where(s => picked(s.Value)).ToDictionary(s => s.Value);
        bool Course(GltfSeries was) => now.TryGetValue(was.Value, out GltfSeries? held) && held.Frames.Length == was.Frames.Length && Follows(held, was);
        return _values.Values.Where(v => picked(v.Value)).All(Course) && now.Values.All(s => _values.ContainsKey(s.Value) || !s.Moves || Unpicked(s));
    }

    // Of each moment, whether a value is the clip's there, whether the file holds its values from one frame to the next or goes evenly between them.
    private bool[] Alike(GltfSeries file, GltfSeries game, float[] moments)
    {
        float[] frames = game.Frames;
        float exact = MathF.Max(file.Exact, game.Exact);
        int Frame(float time) => Math.Clamp((int)MathF.Floor(time * _rate), 0, frames.Length - 1);
        return [.. moments.Select((moment, m) =>
        {
            int before = Frame(moment), after = Math.Min(before + 1, frames.Length - 1);
            float between = float.Lerp(frames[before], frames[after], Math.Clamp(moment * _rate - before, 0f, 1f)), value = file.Frames[m];
            return MathF.Abs(value - between) <= exact + Late * MathF.Abs(frames[after] - frames[before]) || MathF.Abs(value - frames[Frame(moment + Instant)]) <= exact;
        })];
    }

    private static bool Follows(GltfSeries now, GltfSeries was)
    {
        float[] wanted = was.Frames;
        float exact = MathF.Max(now.Exact, was.Exact);
        return Enumerable.Range(0, wanted.Length).All(f =>
        {
            float change = MathF.Max(MathF.Abs(wanted[f] - wanted[Math.Max(f - 1, 0)]), MathF.Abs(wanted[f] - wanted[Math.Min(f + 1, wanted.Length - 1)]));
            // A value that jumps is held to its own frame.
            return MathF.Abs(now.Frames[f] - wanted[f]) <= exact + (was.Stepped ? 0f : Late * change);
        });
    }

    // A file made with other clips has keys for textures they put on a sampler. Where this clip chooses the sampler's texture, one of those that is never chosen says nothing.
    private bool Unpicked(GltfSeries series) => series.Value is GltfPatternValue extra && series.Frames.All(v => v < 0.5f)
        && _values.Keys.OfType<GltfPatternValue>().Any(v => v.Material == extra.Material && v.Sampler == extra.Sampler);

    // Whether the file leaves a clip of values altogether as it is.
    public bool SameValues(IReadOnlyList<GltfSeries> series, ClipKind family) =>
        _values.Count > 0 && SameValues(series, value => (value is GltfBoneShown) == (family == ClipKind.BoneVisibility));
}
