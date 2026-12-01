using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Carries a bone's or a material's new name into the animations of the file, which find what they move by name.</summary>
/// <remarks>
/// Where another model of the file keeps the old name, as where a BotW file holds a fish with and without its bones, what an animation does under that name stays and a copy takes the new one. An
/// animation that already moves something of the new name is left as it is.
/// </remarks>
internal static class AnimationNames
{
    // renamed is the rename itself; before is the document it was made to.
    public static FileChange Follow(EditedFile edited, ModelDocument before, FileChange renamed, int model, int index, bool bone)
    {
        IEnumerable<string> Named(ModelData m) => bone ? m.Skeleton.Select(b => b.Name) : m.Materials.Select(x => x.Name);
        string old = Named(before.Models[model]).ElementAt(index), name = Named(renamed.After.Models[model]).ElementAt(index);
        bool shared = before.Models.Where((_, i) => i != model).Any(m => Named(m).Contains(old));
        AnimationRename rename = new(edited.Names, old, name, shared);
        List<AnimationStep> steps = bone
            ? [.. edited.File.SkeletalAnims.Values.Select(rename.Skeletal).OfType<AnimationStep>(), .. edited.File.VisibilityAnims.Values.Select(rename.Visibility).OfType<AnimationStep>()]
            : [.. edited.File.MaterialAnims.Values.Select(rename.Material).OfType<AnimationStep>()];
        if (steps.Count == 0) return renamed;
        void Apply() { foreach (AnimationStep step in steps) step.Apply(); }
        void Revert() { foreach (AnimationStep step in steps) step.Revert(); }
        Apply();
        return new(Shown(renamed.After, steps), () => { Revert(); renamed.Revert(); }, () => { renamed.Reapply(); Apply(); });
    }

    // The clips of the changed animations are read again; a material clip keeps the pictures it came with.
    private static ModelDocument Shown(ModelDocument document, IReadOnlyList<AnimationStep> steps)
    {
        List<AnimationClip> clips = [.. document.Animations ?? []];
        foreach (AnimationClip fresh in steps.Select(s => s.Read()))
        {
            int at = clips.FindIndex(c => c.Name == fresh.Name && c.Kind.Family() == fresh.Kind.Family());
            if (at < 0) continue;
            clips[at] = clips[at] is MaterialClip kept && fresh is MaterialClip material ? material with { Images = kept.Images } : fresh;
        }

        return document with { Animations = clips };
    }
}
