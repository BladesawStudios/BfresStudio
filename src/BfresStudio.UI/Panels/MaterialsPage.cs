using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab: every material of the file as a list, and the picked one's preview, shader, options and textures.</summary>
/// <remarks>
/// Picking a shape in the outliner picks its material here. The preview is a snapshot of the shapes that use the material, drawn with the game's shaders once and kept, so it costs nothing per
/// frame. A texture row links to the Textures tab when the file carries a texture of that name.
/// </remarks>
public sealed class MaterialsPage(StudioState state, FrameImage images)
{
    private const float PreviewMax = 260f;

    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        // The preview comes first so it is in view whatever the length of the list below it.
        if (state.SelectedMaterial is { } picked) Preview(picked);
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

    private void Preview(MaterialSelection selected)
    {
        using Section section = Section.Begin("Preview");
        if (!section.Open) return;
        float room = ImGui.GetContentRegionAvail().X - 8f, side = Math.Clamp(room, 80f, PreviewMax);
        Vector2 min = ImGui.GetCursorScreenPos() + new Vector2(Math.Max(0f, (room - side) / 2f), 0f), max = min + new Vector2(side);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        ShadedFrame? frame = state.Shaded?.MaterialPreview(selected.Model, selected.Material, state.PreviewShape);
        if (frame is not null) draw.AddImageRounded((IntPtr)images.Get(frame), min, max, Vector2.Zero, Vector2.One, 0xFFFFFFFF, Theme.WidgetRounding);
        else Placeholder(draw, min, max, selected.Model);
        ImGui.Dummy(new Vector2(room, side));
        // Sphere or the file's own shapes; each is drawn once and kept, so flipping back and forth costs nothing after the first time.
        int shape = (int)state.PreviewShape;
        ImGui.PushID("preview shape");
        if (Props.Strip(room, ref shape, ["Sphere", "Mesh"])) state.PreviewShape = (PreviewShape)shape;
        ImGui.PopID();
        GeneralPage.Dim("Snapshot with the game's shaders");
    }

    // What shows in place of the picture: the compile progress while the shaders are being prepared, else why there is none.
    private void Placeholder(ImDrawListPtr draw, Vector2 min, Vector2 max, int model)
    {
        IShadedProvider? shaded = state.Shaded;
        string title = shaded is null ? "Shaded preview is not available." : shaded.Busy ? shaded.Activity : model != 0 ? "The preview covers the first model." : shaded.Status.Length > 0 ? shaded.Status : "Preparing the preview";
        float inset = 10f, width = max.X - min.X - inset * 2f;
        string text = Props.Elide(title, width);
        draw.AddText(new Vector2(min.X + inset, (min.Y + max.Y) / 2f - 14f), ImGui.GetColorU32(Theme.TextDim), text);
        if (shaded is not { Busy: true }) return;
        Vector2 barMin = new(min.X + inset, (min.Y + max.Y) / 2f + 4f), barMax = new(max.X - inset, barMin.Y + 6f);
        draw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(Theme.Gap), 3f);
        if (shaded.Progress >= 0f) draw.AddRectFilled(barMin, new Vector2(barMin.X + Math.Max(6f, (barMax.X - barMin.X) * Math.Clamp(shaded.Progress, 0f, 1f)), barMax.Y), ImGui.GetColorU32(Theme.Accent), 3f);
        else
        {
            float t = (float)(ImGui.GetTime() % 1.6) / 1.6f, ping = t < 0.5f ? t * 2f : (1f - t) * 2f, block = (barMax.X - barMin.X) / 3f, x = barMin.X + ((barMax.X - barMin.X) - block) * ping;
            draw.AddRectFilled(new Vector2(x, barMin.Y), new Vector2(x + block, barMax.Y), ImGui.GetColorU32(Theme.Accent), 3f);
        }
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
