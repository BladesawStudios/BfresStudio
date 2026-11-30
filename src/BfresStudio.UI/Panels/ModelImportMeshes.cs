using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The meshes of a file being imported, one to a row: whether it comes, its colour, its size, the material it gets and anything wrong with it.</summary>
/// <remarks>A mesh's colour is that of its material, as the pictures of the import window draw it.</remarks>
internal static class ModelImportMeshes
{
    // Fills the room there is but for what is to follow it.
    public static void Draw(ModelData model, ModelImportChoices choices, float below)
    {
        ImportedModel imported = choices.Imported!;
        bool skinned = choices.Skinned(model);
        ImGui.BeginChild("meshes", new Vector2(0, -below), ImGuiChildFlags.Border);
        string[] materials = [.. model.Materials.Select(m => m.Name)];
        for (int i = 0; i < imported.Meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[i];
            ImGui.PushID(i);
            ImGui.Checkbox("##in", ref choices.Include[i]);
            ImGui.SameLine();
            Vector2 at = ImGui.GetCursorScreenPos(), swatch = new(Theme.Swatch);
            float inset = (ImGui.GetFrameHeight() - Theme.Swatch) / 2f;
            ImGui.GetWindowDrawList().AddRectFilled(at + new Vector2(0, inset), at + new Vector2(0, inset) + swatch, ImGui.GetColorU32(new Vector4(Theme.Distinct(choices.Material[i]), 1f)), Theme.ListRounding);
            ImGui.Dummy(swatch);
            ImGui.SameLine();
            ImGui.TextUnformatted(Props.Elide($"{mesh.Name}  ({mesh.Indices.Length / 3:N0} triangles)", Theme.MeshNameWidth));
            ImGui.SameLine(Theme.MeshMaterialAt);
            ImGui.SetNextItemWidth(Flow.Fit(Theme.ComboWidth));
            ImGui.Combo("##material", ref choices.Material[i], materials, materials.Length);
            if (ModelImport.Problem(mesh, skinned, model) is { } problem)
            {
                ImGui.SameLine();
                ImGui.TextColored(Theme.Warn, problem);
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
    }
}
