using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab: every material of the file as a list, and the picked one's shader, options and textures.</summary>
/// <remarks>Picking a shape in the outliner picks its material here. A texture row links to the Textures tab when the file carries a texture of that name.</remarks>
public sealed class MaterialsPage(StudioState state)
{
    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        List();
        if (state.SelectedMaterial is not { } selected) return;
        MaterialData material = document.Models[selected.Model].Materials[selected.Material];
        Shader(material);
        Options(material);
        Textures(material);
    }

    private void List()
    {
        using Section section = Section.Begin("Materials");
        if (!section.Open) return;
        ModelDocument document = state.Document!;
        bool single = document.Models.Count == 1;
        for (int m = 0; m < document.Models.Count; m++)
            for (int i = 0; i < document.Models[m].Materials.Count; i++)
            {
                string name = document.Models[m].Materials[i].Name;
                bool picked = state.SelectedMaterial is { } s && s.Model == m && s.Material == i;
                if (ImGui.Selectable((single ? name : $"{document.Models[m].Name} / {name}") + $"##material{m}.{i}", picked)) state.SelectedMaterial = new MaterialSelection(m, i);
            }

        if (document.MaterialCount == 0) GeneralPage.Dim("This file has no materials.");
    }

    private static void Shader(MaterialData material)
    {
        using Section section = Section.Begin("Shader");
        if (!section.Open) return;
        Props.Clipped("Archive", material.ShaderArchive);
        Props.Clipped("Shading Model", material.ShadingModel);
        Props.Value("Parameters", material.ParameterCount.ToString());
        Props.Value("Render Info", material.RenderInfoCount.ToString());
    }

    private static void Options(MaterialData material)
    {
        using Section section = Section.Begin($"Options ({material.Options.Count})", false);
        if (!section.Open) return;
        if (material.Options.Count == 0) GeneralPage.Dim("No shader options.");
        foreach (var option in material.Options) Props.Clipped(option.Key, option.Value);
    }

    private void Textures(MaterialData material)
    {
        using Section section = Section.Begin($"Textures ({material.Textures.Count})");
        if (!section.Open) return;
        if (material.Textures.Count == 0) GeneralPage.Dim("No textures.");
        foreach (MaterialTexture texture in material.Textures)
        {
            ImGui.PushID(texture.Sampler);
            ImGui.AlignTextToFramePadding();
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(texture.Sampler);
            ImGui.PopStyleColor();
            ImGui.SameLine(Theme.LabelWidth);
            if (ImGui.Selectable(texture.Texture + "##link")) state.ShowTexture(texture.Texture);
            ImGui.PopID();
        }
    }
}
