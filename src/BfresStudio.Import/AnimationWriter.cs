using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;

namespace BfresStudio.Import;

/// <summary>Puts clips into a Switch BFRES file as its animations.</summary>
/// <remarks>A clip takes the place of the file's animation of its name and family, where there is one, and otherwise joins them.</remarks>
internal static class AnimationWriter
{
    // scaling is how the skeleton a skeletal clip was made for scales. Returns the steps that take the clip out of the file again and put it back.
    public static (Action Revert, Action Reapply) Put(ResFile file, AnimationClip clip, BoneScaling scaling, IReadOnlyDictionary<ulong, string>? names)
    {
        if (file.Platform == BfresPlatform.WiiU) throw new InvalidOperationException("Animations cannot be saved into Wii U files.");
        bool switch2 = file.Platform == BfresPlatform.Switch2;
        return clip switch
        {
            SkeletalClip skeletal => Put(file.SkeletalAnims, clip.Name, names, old => SkeletalAnimWriter.Write(skeletal, old, scaling, switch2, names), a => a.Name),
            MaterialClip material => Put(file.MaterialAnims, clip.Name, names, old => MaterialAnimWriter.Write(material, old, switch2, names), a => a.Name),
            VisibilityClip visibility => Put(file.VisibilityAnims, clip.Name, names, old => VisibilityAnimWriter.Write(visibility, old, switch2, names), a => a.Name),
            _ => throw new InvalidOperationException("That kind of animation cannot be saved."),
        };
    }

    private static (Action, Action) Put<T>(ResDict<T> animations, string name, IReadOnlyDictionary<ulong, string>? names, Func<T?, T> write, Func<T, string> keyOf) where T : class
    {
        string? key = animations.Keys.FirstOrDefault(k => BfresImporter.Named(k, names) == name);
        T? old = key is null ? null : animations[key];
        T fresh = write(old);
        string stored = key ?? keyOf(fresh);
        // Setting an entry that is there keeps its place and the hash it is stored under.
        Action reapply = () => animations[stored] = fresh;
        Action revert = old is null ? () => animations.Remove(stored) : () => animations[stored] = old;
        reapply();
        return (revert, reapply);
    }
}
