using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The axis ball widget in the corner of the viewport: it shows the camera's orientation and snaps the camera to an axis view when a ball is clicked.</summary>
/// <remarks>
/// Each axis has a labelled ball on its positive end and a plain one on its negative end, drawn far to near so the near ones cover the far ones. The ball under the mouse is outlined
/// and a left click on it snaps the camera to the view that looks at that side. <see cref="Draw"/> returns true while the mouse is over the widget, so the viewport leaves its own
/// mouse handling alone.
/// </remarks>
public sealed class NavigationGizmo
{
    private const float Radius = 44f, Reach = 31f, Margin = 14f;

    private static readonly (Vector3 Axis, string Label, Vector4 Color, ViewPreset View)[] Balls =
    [
        (Vector3.UnitX, "X", Theme.Hex(0xd9485f), ViewPreset.Right), (-Vector3.UnitX, "", Theme.Hex(0xd9485f), ViewPreset.Left),
        (Vector3.UnitY, "Y", Theme.Hex(0x8fc247), ViewPreset.Top), (-Vector3.UnitY, "", Theme.Hex(0x8fc247), ViewPreset.Bottom),
        (Vector3.UnitZ, "Z", Theme.Hex(0x4a8bdc), ViewPreset.Front), (-Vector3.UnitZ, "", Theme.Hex(0x4a8bdc), ViewPreset.Back),
    ];

    public bool Draw(ImDrawListPtr draw, Rect viewport, OrbitCamera camera)
    {
        Vector2 centre = new(viewport.X + viewport.Width - Radius - Margin, viewport.Y + Radius + Margin);
        Vector2 mouse = ImGui.GetIO().MousePos;
        bool over = Vector2.DistanceSquared(mouse, centre) <= Radius * Radius;
        if (over) draw.AddCircleFilled(centre, Radius, ImGui.GetColorU32(new Vector4(1, 1, 1, 0.06f)), 48);

        Vector3 right = camera.Right, up = camera.Up, toward = camera.Backward;
        var placed = Balls.Select(b => (Ball: b, Offset: new Vector2(Vector3.Dot(b.Axis, right), -Vector3.Dot(b.Axis, up)) * Reach, Depth: Vector3.Dot(b.Axis, toward)))
            .OrderBy(p => p.Depth).ToArray();
        int hovered = -1;
        for (int i = placed.Length - 1; i >= 0 && over; i--)
        {
            float r = placed[i].Ball.Label.Length > 0 ? 9f : 7f;
            if (Vector2.Distance(mouse, centre + placed[i].Offset) > r + 1f) continue;
            hovered = i;
            break;
        }

        for (int i = 0; i < placed.Length; i++) DrawBall(draw, centre + placed[i].Offset, placed[i].Ball, i == hovered, placed[i].Depth);
        if (hovered >= 0 && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) camera.Snap(placed[hovered].Ball.View);
        return over;
    }

    private static void DrawBall(ImDrawListPtr draw, Vector2 at, (Vector3 Axis, string Label, Vector4 Color, ViewPreset View) ball, bool hovered, float depth)
    {
        bool positive = ball.Label.Length > 0;
        float radius = positive ? 9f : 7f, shade = 0.78f + 0.22f * depth;
        Vector4 fill = positive ? ball.Color : ball.Color with { W = 0.55f };
        fill = new Vector4(fill.X * shade, fill.Y * shade, fill.Z * shade, fill.W);
        draw.AddCircleFilled(at, radius, ImGui.GetColorU32(fill), 24);
        if (!positive) draw.AddCircle(at, radius, ImGui.GetColorU32(ball.Color with { W = 0.9f }), 24, 1f);
        if (hovered) draw.AddCircle(at, radius + 1.5f, ImGui.GetColorU32(Theme.TextBright), 24, 1.5f);
        if (!positive) return;
        Vector2 text = ImGui.CalcTextSize(ball.Label);
        draw.AddText(at - text / 2f, ImGui.GetColorU32(new Vector4(0.08f, 0.08f, 0.08f, 1f)), ball.Label);
    }
}
