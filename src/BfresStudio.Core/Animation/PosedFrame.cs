using System.Numerics;

namespace BfresStudio;

/// <summary>One model's pose: where each bone is, and what takes a vertex from the bind pose to this one for each bone.</summary>
/// <remarks>Both are in the skeleton's order and in model space.</remarks>
public sealed record PosedModel(Matrix4x4[] Bones, Matrix4x4[] Skin);

/// <summary>What a document looks like at one moment of its animations: everything the views are told to draw differently from the file.</summary>
/// <remarks>A model with no pose, null, is drawn as it is in the file.</remarks>
public sealed record PosedFrame(IReadOnlyList<PosedModel?> Models)
{
    // The pose a clip gives a document, or null when no skeleton in it has any bone the clip moves.
    public static PosedFrame? Of(ModelDocument document, SkeletalClip clip, float frame)
    {
        PosedModel?[] models = [.. document.Models.Select(m => Pose(m, clip, frame))];
        return models.Any(m => m is not null) ? new PosedFrame(models) : null;
    }

    private static PosedModel? Pose(ModelData model, SkeletalClip clip, float frame)
    {
        if (SkeletonMatch.Shared(clip.Tracks.Select(t => t.Bone), model) == 0) return null;
        Matrix4x4[] bind = BoneMath.BindWorld(model), posed = SkeletonSampler.World(model, clip, frame);
        Matrix4x4[] skin = new Matrix4x4[posed.Length];
        // A bone the bind pose flattens to nothing cannot be undone, and leaves its vertices where they are.
        for (int i = 0; i < skin.Length; i++) skin[i] = Matrix4x4.Invert(bind[i], out Matrix4x4 undo) ? undo * posed[i] : Matrix4x4.Identity;
        return new PosedModel(posed, skin);
    }
}
