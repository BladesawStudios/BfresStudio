using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The choice of which model of a file a window is about.</summary>
/// <remarks>A file of one model has nothing to choose, so nothing is drawn for it.</remarks>
internal static class ModelCombo
{
    // True when another model was picked this frame.
    public static bool Draw(ModelDocument document, ref int model, string label = "Model", float? width = null)
    {
        if (document.Models.Count < 2) return false;
        string[] names = [.. document.Models.Select(m => m.Name)];
        int picked = Math.Clamp(model, 0, names.Length - 1);
        ImGui.SetNextItemWidth(width ?? Flow.Fit(Theme.ComboWidth));
        bool changed = ImGui.Combo(label, ref picked, names, names.Length) && picked != model;
        model = picked;
        return changed;
    }
}
