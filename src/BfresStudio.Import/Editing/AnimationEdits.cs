namespace BfresStudio.Import;

/// <summary>Puts imported animations into a file, in place of those of the same name and family.</summary>
/// <remarks><see cref="AnimationWriter"/> writes each clip. If one is refused, those already written are taken back.</remarks>
internal sealed class AnimationEdits(EditedFile edited)
{
    public FileChange Import(ModelDocument doc, ImportAnimations e)
    {
        BoneScaling scaling = (uint)e.Model < (uint)doc.Models.Count ? doc.Models[e.Model].Scaling : throw new InvalidOperationException("That model is not in the file.");
        List<AnimationClip> clips = [.. doc.Animations ?? []];
        List<Action> reverts = [], reapplies = [];
        void Revert()
        {
            for (int i = reverts.Count - 1; i >= 0; i--) reverts[i]();
        }

        try
        {
            foreach (AnimationClip clip in e.Clips)
            {
                (Action revert, Action reapply) = AnimationWriter.Put(edited.File, clip, scaling, edited.Names);
                reverts.Add(revert);
                reapplies.Add(reapply);
                int at = clips.FindIndex(c => c.Name == clip.Name && c.Kind.Family() == clip.Kind.Family());
                if (at < 0) clips.Add(clip);
                else clips[at] = clip;
            }
        }
        catch
        {
            Revert();
            throw;
        }

        return new(doc with { Animations = clips }, Revert, () => { foreach (Action again in reapplies) again(); });
    }
}
