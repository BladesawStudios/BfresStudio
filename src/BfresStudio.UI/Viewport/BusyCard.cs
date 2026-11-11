using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A card over the viewport that shows slow background work: a title, a progress bar and the detail line.</summary>
/// <remarks>The bar fills to the progress when it is known (0 to 1) and otherwise slides a block back and forth, so it is always visibly alive. It takes no input.</remarks>
public static class BusyCard
{
    public static void Draw(ImDrawListPtr draw, Rect area, string title, string detail, float progress)
    {
        const float Width = 380f, Height = 86f, Pad = 16f;
        Vector2 min = new(area.X + (area.Width - Width) / 2f, area.Y + (area.Height - Height) / 2f), max = min + new Vector2(Width, Height);
        draw.AddRectFilled(min + new Vector2(0, 3), max + new Vector2(0, 3), 0x66000000, 8f);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Header), 8f);
        draw.AddRect(min, max, ImGui.GetColorU32(Theme.Outline), 8f);
        draw.AddText(min + new Vector2(Pad, 12), ImGui.GetColorU32(Theme.TextBright), title);

        Vector2 barMin = min + new Vector2(Pad, 36), barMax = new(max.X - Pad, barMin.Y + 8);
        draw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(Theme.Gap), 4f);
        float width = barMax.X - barMin.X;
        if (progress >= 0f) draw.AddRectFilled(barMin, new Vector2(barMin.X + MathF.Max(8f, width * Math.Clamp(progress, 0f, 1f)), barMax.Y), ImGui.GetColorU32(Theme.Accent), 4f);
        else
        {
            // A block of a third of the bar eases across and back.
            float t = (float)(ImGui.GetTime() % 1.6) / 1.6f, ping = t < 0.5f ? t * 2f : (1f - t) * 2f, eased = ping * ping * (3f - 2f * ping);
            float block = width / 3f, x = barMin.X + (width - block) * eased;
            draw.AddRectFilled(new Vector2(x, barMin.Y), new Vector2(x + block, barMax.Y), ImGui.GetColorU32(Theme.Accent), 4f);
        }

        string text = progress >= 0f ? $"{detail}   {(int)(progress * 100)}%" : detail;
        draw.PushClipRect(new Vector2(min.X + Pad, min.Y), new Vector2(max.X - Pad, max.Y), true);
        draw.AddText(min + new Vector2(Pad, 54), ImGui.GetColorU32(Theme.TextDim), text);
        draw.PopClipRect();
    }
}
