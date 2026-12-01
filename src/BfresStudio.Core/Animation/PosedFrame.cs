using System.Numerics;

namespace BfresStudio;

/// <summary>One model's pose: where each bone is, and what takes a vertex from the bind pose to this one for each bone.</summary>
/// <remarks>Both are in the skeleton's order and in model space.</remarks>
public sealed record PosedModel(Matrix4x4[] Bones, Matrix4x4[] Skin);

/// <summary>One word a clip's curve gives a material's parameter at a moment.</summary>
/// <remarks><see cref="Offset"/> is the byte of the parameter as the file stores it, and a texture matrix is stored as its mode, scale, turn and shift.</remarks>
public sealed record ParamWrite(MaterialSelection Material, string Param, int Offset, uint Bits);

/// <summary>What a document looks like at one moment of its animations: everything the views are told to draw differently from the file.</summary>
/// <remarks>
/// A null model pose means the file's. <see cref="Materials"/> holds changed materials whole, <see cref="Unseen"/> shapes hidden by their bones, <see cref="Writes"/> every curve value and
/// <see cref="Images"/> clip textures. Later clips win.
/// </remarks>
public sealed record PosedFrame(IReadOnlyList<PosedModel?> Models)
{
    public IReadOnlyDictionary<MaterialSelection, MaterialData> Materials { get; init; } = new Dictionary<MaterialSelection, MaterialData>();

    public IReadOnlySet<ShapeSelection> Unseen { get; init; } = new HashSet<ShapeSelection>();

    public IReadOnlyList<TextureImage> Images { get; init; } = [];

    public IReadOnlyList<ParamWrite> Writes { get; init; } = [];

    public IReadOnlySet<MaterialSelection> HiddenMaterials(IReadOnlySet<MaterialSelection> resting)
    {
        if (Materials.Count == 0) return resting;
        HashSet<MaterialSelection> hidden = [.. resting];
        foreach (var (at, material) in Materials)
            if (material.Visible) hidden.Remove(at);
            else hidden.Add(at);
        return hidden;
    }

    public IReadOnlySet<ShapeSelection>? HiddenShapes(IReadOnlySet<ShapeSelection>? resting) =>
        Unseen.Count == 0 ? resting : new HashSet<ShapeSelection>(Unseen.Concat(resting ?? Enumerable.Empty<ShapeSelection>()));

    public static PosedFrame? Of(ModelDocument document, AnimationClip clip, float frame) => Of(document, [(clip, frame)]);

    // Null when no clip names anything in the document.
    public static PosedFrame? Of(ModelDocument document, IReadOnlyList<(AnimationClip Clip, float Frame)> layers)
    {
        PosedModel?[] models = new PosedModel?[document.Models.Count];
        Dictionary<MaterialSelection, MaterialData> materials = [];
        List<ParamWrite> writes = [];
        Dictionary<string, bool> bones = new(StringComparer.Ordinal);
        foreach (var (clip, frame) in layers)
            switch (clip)
            {
                case SkeletalClip skeletal:
                    for (int i = 0; i < models.Length; i++) models[i] = Pose(document.Models[i], skeletal, frame) ?? models[i];
                    break;
                case MaterialClip material:
                    MaterialPose.Gather(document, material, frame, materials, writes);
                    break;
                case VisibilityClip visibility:
                    foreach (BoneVisibilityTrack track in visibility.Tracks) bones[track.Bone] = track.Visible.IsOn(frame);
                    break;
            }

        bool named = bones.Count > 0 && document.Models.Any(m => m.Skeleton.Any(b => bones.ContainsKey(b.Name)));
        if (!named && materials.Count == 0 && models.All(m => m is null)) return null;
        return new PosedFrame(models)
        {
            Materials = materials,
            Unseen = Unhung(document, bones),
            Writes = writes,
            Images = [.. layers.Select(l => l.Clip).OfType<MaterialClip>().SelectMany(c => c.Images).Distinct()],
        };
    }

    private static HashSet<ShapeSelection> Unhung(ModelDocument document, Dictionary<string, bool> bones)
    {
        HashSet<ShapeSelection> unseen = [];
        if (bones.Count == 0) return unseen;
        for (int m = 0; m < document.Models.Count; m++)
        {
            ModelData model = document.Models[m];
            for (int s = 0; s < model.Shapes.Count; s++)
            {
                int bone = model.Shapes[s].Bone;
                if ((uint)bone < (uint)model.Skeleton.Count && bones.TryGetValue(model.Skeleton[bone].Name, out bool seen) && !seen) unseen.Add(new ShapeSelection(m, s));
            }
        }

        return unseen;
    }

    private static PosedModel? Pose(ModelData model, SkeletalClip clip, float frame)
    {
        if (SkeletonMatch.Shared(clip.Tracks.Select(t => t.Bone), model) == 0) return null;
        Matrix4x4[] bind = BoneMath.BindWorld(model), posed = SkeletonSampler.World(model, clip, frame);
        Matrix4x4[] skin = new Matrix4x4[posed.Length];
        // A bone scaled to nothing can't be inverted, so its vertices stay put.
        for (int i = 0; i < skin.Length; i++) skin[i] = Matrix4x4.Invert(bind[i], out Matrix4x4 undo) ? undo * posed[i] : Matrix4x4.Identity;
        return new PosedModel(posed, skin);
    }
}
