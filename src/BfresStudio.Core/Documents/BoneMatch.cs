using System.Numerics;

namespace BfresStudio;

/// <summary>Whether two imported skeletons are the same one: bones of the same names, hung alike, that stand the same in the model at rest.</summary>
/// <remarks>
/// Bones are compared by where they stand in the model, which says the same however a file splits a bone's turn and scale between the two. What storing floats leaves behind counts as no difference,
/// and more of it is allowed the farther a bone stands from the middle of the model.
/// </remarks>
public static class BoneMatch
{
    private const float Moved = 1e-4f, Far = 2e-6f, Turned = 2e-4f;

    public static bool Same(IReadOnlyList<ImportedBone> was, IReadOnlyList<ImportedBone> now) =>
        Each(was, now, (a, b) => Placed(a, b) && Enumerable.Range(0, 3).All(axis => Alike(Row(a.BindWorld, axis), Row(b.BindWorld, axis))));

    // Whether the second skeleton is the first with the scale taken out of every bone that had one.
    public static bool Unscaled(IReadOnlyList<ImportedBone> was, IReadOnlyList<ImportedBone> now)
    {
        bool dropped = false;
        bool alike = Each(was, now, (a, b) => Placed(a, b) && Enumerable.Range(0, 3).All(axis =>
        {
            Vector3 had = Row(a.BindWorld, axis), has = Row(b.BindWorld, axis);
            dropped |= MathF.Abs(had.Length() - 1f) > Turned;
            return had.Length() > 0f && MathF.Abs(has.Length() - 1f) <= Turned && Alike(Vector3.Normalize(had), has);
        }));
        return alike && dropped;
    }

    private static bool Each(IReadOnlyList<ImportedBone> was, IReadOnlyList<ImportedBone> now, Func<ImportedBone, ImportedBone, bool> alike)
    {
        if (was.Count != now.Count) return false;
        Dictionary<string, ImportedBone> named = new(StringComparer.Ordinal);
        foreach (ImportedBone bone in now) named.TryAdd(bone.Name, bone);
        static string Above(IReadOnlyList<ImportedBone> bones, ImportedBone bone) => (uint)bone.ParentIndex < (uint)bones.Count ? bones[bone.ParentIndex].Name : "";
        return was.All(a => named.TryGetValue(a.Name, out ImportedBone? b) && Above(was, a) == Above(now, b) && alike(a, b));
    }

    private static bool Placed(ImportedBone a, ImportedBone b) =>
        Vector3.Distance(a.BindWorld.Translation, b.BindWorld.Translation) <= Moved + Far * a.BindWorld.Translation.Length();

    private static bool Alike(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Turned * MathF.Max(1f, a.Length());

    private static Vector3 Row(Matrix4x4 m, int axis) => axis switch { 0 => new(m.M11, m.M12, m.M13), 1 => new(m.M21, m.M22, m.M23), _ => new(m.M31, m.M32, m.M33) };
}
