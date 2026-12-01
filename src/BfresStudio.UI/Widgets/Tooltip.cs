using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Tooltips with their own padding and spacing.</summary>
/// <remarks>The theme leaves windows without padding, so tooltips that need some go through here.</remarks>
public static class Tooltip
{
    private const int Vars = 2;

    public static void Begin()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 6));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6, 4));
        ImGui.BeginTooltip();
    }

    public static void End()
    {
        ImGui.EndTooltip();
        ImGui.PopStyleVar(Vars);
    }

    public static void Show(string text)
    {
        Begin();
        ImGui.TextUnformatted(text);
        End();
    }
}
