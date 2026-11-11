using System.Numerics;

namespace BfresStudio;

/// <summary>Where each bone of a skeleton is drawn from and to, and which parent-to-child links are drawn as thin lines instead of bones.</summary>
/// <remarks>
/// <para>
/// A bone file stores only where each joint is, not how long a bone is, so the length is chosen: a bone with children reaches the head of its main child (the one with the biggest subtree, so a spine runs
/// up the spine and not out to a skirt tag), but never further than <c>maxLength</c>, so a hub whose children are scattered does not throw spears across the model. A bone with no children is a short stub
/// that continues the line from its parent. A bone that is not its parent's main child is joined to the parent by a link, which the viewport draws as a faint line, the way Blender draws the relationship of
/// a bone that is not connected.
/// </para>
/// <para>
/// The picker uses the same segments, so what is clicked is what is drawn.
/// </para>
/// </remarks>
public static class SkeletonLayout
{
    /// <summary>One bone's line: its head, its tail, and whether it has any length to draw (a bone with no neighbour to point to has not).</summary>
    public readonly record struct Segment(Vector3 Head, Vector3 Tail, bool Drawn);

    public sealed record Result(Segment[] Segments, IReadOnlyList<(int Parent, int Child)> Links);

    private const float Same = 1e-5f;

    public static Result Build(IReadOnlyList<BoneData> bones, float maxLength)
    {
        int count = bones.Count;
        List<int>[] children = new List<int>[count];
        for (int i = 0; i < count; i++) children[i] = [];
        for (int i = 0; i < count; i++)
        {
            int parent = bones[i].Parent;
            if (parent >= 0 && parent < count && parent != i) children[parent].Add(i);
        }

        int[] size = new int[count];
        bool[] done = new bool[count];
        for (int i = 0; i < count; i++) Size(i, children, size, done, 0);

        Segment[] segments = new Segment[count];
        int[] main = new int[count];
        List<(int, int)> links = [];
        for (int i = 0; i < count; i++)
        {
            Vector3 head = bones[i].Head;
            main[i] = -1;
            // The main child is the one with the biggest subtree that stands somewhere other than at the head; nearer wins a tie.
            foreach (int child in children[i])
            {
                if ((bones[child].Head - head).LengthSquared() < Same) continue;
                if (main[i] < 0 || size[child] > size[main[i]] || (size[child] == size[main[i]] && Dist(bones, head, child) < Dist(bones, head, main[i]))) main[i] = child;
            }

            if (main[i] >= 0)
            {
                Vector3 to = bones[main[i]].Head - head;
                float length = to.Length();
                segments[i] = new Segment(head, length > maxLength ? head + to / length * maxLength : bones[main[i]].Head, true);
                continue;
            }

            int p = bones[i].Parent;
            if (p >= 0 && p < count && p != i && (head - bones[p].Head).LengthSquared() > Same)
            {
                Vector3 along = head - bones[p].Head;
                float length = MathF.Min(along.Length() * 0.35f, maxLength * 0.5f);
                segments[i] = new Segment(head, head + Vector3.Normalize(along) * length, true);
            }
            else segments[i] = new Segment(head, head, false);
        }

        for (int i = 0; i < count; i++)
            foreach (int child in children[i])
                if (child != main[i] && (bones[child].Head - bones[i].Head).LengthSquared() > Same) links.Add((i, child));
        return new Result(segments, links);
    }

    private static float Dist(IReadOnlyList<BoneData> bones, Vector3 head, int child) => (bones[child].Head - head).LengthSquared();

    // The number of bones under and including this one; the guard stops a file whose bones name each other as parents.
    private static int Size(int i, List<int>[] children, int[] size, bool[] done, int depth)
    {
        if (done[i]) return size[i];
        if (depth > children.Length) return 1;
        int total = 1;
        foreach (int child in children[i]) total += Size(child, children, size, done, depth + 1);
        size[i] = total;
        done[i] = true;
        return total;
    }
}
