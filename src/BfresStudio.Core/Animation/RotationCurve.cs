using System.Numerics;

namespace BfresStudio;

/// <summary>A rotation at a frame.</summary>
/// <remarks>The quaternion is of unit length.</remarks>
public readonly record struct RotationKey(float Frame, Quaternion Rotation);

/// <summary>A rotation over time, as unit quaternions in the order of their frames.</summary>
/// <remarks>Between two keys the rotation turns along the shorter arc, and outside the keys it holds the nearest one.</remarks>
public sealed record RotationCurve(IReadOnlyList<RotationKey> Keys)
{
    public Quaternion At(float frame)
    {
        if (Keys.Count == 0) return Quaternion.Identity;
        if (frame <= Keys[0].Frame) return Keys[0].Rotation;
        if (frame >= Keys[^1].Frame) return Keys[^1].Rotation;
        int low = 0, high = Keys.Count - 1;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (Keys[middle].Frame <= frame) low = middle;
            else high = middle;
        }

        float span = Keys[high].Frame - Keys[low].Frame;
        return span <= 0f ? Keys[high].Rotation : Quaternion.Slerp(Keys[low].Rotation, Keys[high].Rotation, (frame - Keys[low].Frame) / span);
    }
}
