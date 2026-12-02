using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Under a material's texture slot that holds an array or a volume, picks the layer or slice the viewport shows for it.</summary>
/// <remarks>The games' shaders and parameters choose the layer themselves, so this changes only the view and is not saved.</remarks>
internal static class SlotLayerPicker
{
    public static void Draw(StudioState state, MaterialTexture texture, int slot)
    {
        if (state.Selection.Material is not { } picked || state.Document?.Textures.FirstOrDefault(t => t.Name == texture.Texture) is not { Steps: > 1 } info) return;
        float layer = texture.Layer;
        if (Props.Slider(info.Depth > 1 ? "  Slice" : "  Layer", ref layer, 0, info.Steps - 1, "%.0f") && (int)MathF.Round(layer) != texture.Layer)
            state.Edit(new SetSlotLayer(picked.Model, picked.Material, slot, (int)MathF.Round(layer)));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Only the viewport changes. The game's shader picks the layer.");
    }
}
