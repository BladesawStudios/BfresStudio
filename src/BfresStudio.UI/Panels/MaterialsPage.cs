using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab: every material of the file as a grid of preview spheres to click, and the picked one's shader, textures, parameters, render info and shader options.</summary>
/// <remarks>
/// A right click on a thumbnail offers to replace the material. Picking a shape in the outliner picks its material here. Each preview is a snapshot drawn with the game's shaders once and kept (a sphere, or the shapes that use the material), so it costs nothing per
/// frame. A texture row links to the Textures tab when the file carries a texture of that name.
/// </remarks>
public sealed class MaterialsPage(StudioState state, ViewportRenderer renderer)
{
    private FrameImage images => renderer.Images;
    private const float Thumb = 72f;
    private const string GameTag = "Game";
    private readonly AddMaterialPicker _picker = new(state, renderer.Images);
    private readonly AnimatedValues _animated = new(state);
    private readonly ShaderLookup _shaders = new(state);
    private readonly MaterialParameters _parameters = new(state);
    private readonly MaterialRenderInfo _renderInfo = new(state);
    private readonly MaterialOptions _options = new(state);

    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        Grid(document);
        _picker.Draw();
        if (state.Selection.Material is not { } selected) return;
        MaterialData material = document.Models[selected.Model].Materials[selected.Material];
        Shader(material);
        _animated.Draw(material);
        Textures(material);
        Settings(document, material, selected);
    }

    // Every material as a thumbnail, the way Blender's material browser shows them: a snapshot drawn with the game's shaders, one click to pick; the name is in the tooltip and in the Shader section.
    private void Grid(ModelDocument document)
    {
        using Section section = Section.Begin("Materials");
        if (!section.Open) return;
        ImGui.BeginDisabled(document.Editor is null);
        if (ImGui.Button("Add Material...")) _picker.Open();
        ImGui.EndDisabled();
        if (document.MaterialCount == 0)
        {
            GeneralPage.Dim("This file has no materials.");
            return;
        }

        float width = ImGui.GetContentRegionAvail().X - 4f, gap = 6f;
        int columns = Math.Max(1, (int)((width + gap) / (Thumb + gap)));
        float side = MathF.Floor((width - gap * (columns - 1)) / columns);
        int shape = (int)state.PreviewShape;
        ImGui.PushID("preview shape");
        if (Props.Strip(width, ref shape, ["Mesh", "Sphere"])) state.PreviewShape = (PreviewShape)shape;
        ImGui.PopID();
        ImGui.Dummy(new Vector2(0, 2));
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        int index = 0;
        for (int m = 0; m < document.Models.Count; m++)
            for (int i = 0; i < document.Models[m].Materials.Count; i++, index++)
            {
                if (index % columns != 0) ImGui.SameLine(0f, gap);
                Tile(draw, m, i, document.Models[m].Materials[i].Name, side);
            }

        if (state.Shaded is { Busy: true } shaded) GeneralPage.Dim(shaded.Activity);
        else if (state.Shaded is null) GeneralPage.Dim("Decompiled previews are not available.");
    }

    private void Tile(ImDrawListPtr draw, int model, int material, string name, float side)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(side);
        bool clicked = ImGui.InvisibleButton($"##material{model}.{material}", new Vector2(side));
        bool hot = ImGui.IsItemHovered(), picked = state.Selection.Material is { } s && s.Model == model && s.Material == material;
        Menu(model, material);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        ShadedFrame? frame = state.Shaded?.MaterialPreview(model, material, state.PreviewShape);
        bool hidden = state.Visibility.IsHidden(model, material);
        if (frame is not null) draw.AddImageRounded((IntPtr)images.Get(frame), min, max, Vector2.Zero, Vector2.One, hidden ? 0x55FFFFFF : 0xFFFFFFFF, Theme.WidgetRounding);
        if (picked) draw.AddRect(min, max, ImGui.GetColorU32(Theme.Accent), Theme.WidgetRounding, ImDrawFlags.None, 2f);
        else if (hot) draw.AddRect(min, max, ImGui.GetColorU32(Theme.Hex(0x6a6a6a)), Theme.WidgetRounding, ImDrawFlags.None, 1f);

        // The eye in the corner shows or hides every shape that uses the material; a click on it does not select.
        Vector2 eye = new(max.X - 12f, min.Y + 12f);
        bool onEye = hot && Vector2.Distance(ImGui.GetMousePos(), eye) < 11f;
        if (hot || hidden) Icons.Eye(draw, eye, !hidden, ImGui.GetColorU32(onEye ? Theme.TextBright : hidden ? Theme.TextDim : Theme.Text with { W = 0.8f }));
        if (hot) ImGui.SetTooltip(onEye ? (hidden ? "Show" : "Hide") : name);
        if (!clicked) return;
        if (onEye) state.Visibility.SetMaterialHidden(model, material, !hidden);
        else state.Selection.SelectMaterial(new MaterialSelection(model, material));
    }

    // The menu of a right click on a thumbnail; only a file that can be edited has one.
    private void Menu(int model, int material)
    {
        if (state.Document?.Editor is null || !PopupMenu.Begin($"materialMenu{model}.{material}", context: true)) return;
        if (PopupMenu.Item("Replace...", "Keeps textures on matching samplers.")) _picker.OpenReplace(model, material);
        PopupMenu.End();
    }

    private void Shader(MaterialData material)
    {
        using Section section = Section.Begin("Shader");
        if (!section.Open) return;
        // The id must not be that of the material's picture above, which is drawn in the same window.
        if (Props.Editable("Name", $"materialName{state.Selection.Material?.Model}.{state.Selection.Material?.Material}", material.Name) is { } name && state.Selection.Material is { } picked)
            state.Edit(new RenameMaterial(picked.Model, picked.Material, name));
        Props.Clipped("Archive", material.ShaderArchive);
        Props.Clipped("Shading Model", material.ShadingModel);
        Props.Value("Parameters", material.ParameterCount.ToString());
        Props.Value("Render Info", material.RenderInfoCount.ToString());
    }

    // What the material tells its shader and the engine; a file that cannot be edited shows it greyed. The game's shaders are only read once a section that needs them is open.
    private void Settings(ModelDocument document, MaterialData material, MaterialSelection selected)
    {
        Func<MaterialShaders?> shaders = () => _shaders.Of(document, material);
        ImGui.BeginDisabled(document.Editor is null);
        _parameters.Draw(material, selected);
        _renderInfo.Draw(material, selected, shaders);
        _options.Draw(material, selected, shaders);
        ImGui.EndDisabled();
    }

    private static void Explain(SamplerHint hint)
    {
        Tooltip.Begin();
        ImGui.PushTextWrapPos(Theme.TooltipWidth);
        ImGui.TextUnformatted(hint.Title);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(hint.Meaning);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        Tooltip.End();
    }

    // The texture under the pointer in a slot's list, shown large in the middle of the window over everything with its name, the slot's sampler and the texture's format, size and mips.
    private void FloatingTexture(TextureInfo texture, string sampler)
    {
        const float Box = 360f;
        ImDrawListPtr draw = ImGui.GetForegroundDrawList();
        Vector2 screen = ImGui.GetIO().DisplaySize;
        SamplerHint? hint = SamplerHints.Find(sampler);
        string[] lines = [texture.Name, $"Sampler  {sampler}" + (hint is null ? "" : $"  ({hint.Title})"), $"{texture.Width} x {texture.Height}  {texture.Format}", (texture.Shared ? "Game texture" : "In this file") + $"  -  {Words.Count(texture.MipCount, "mip level")}" + (texture.ArrayLength > 1 ? $", {texture.ArrayLength} layers" : "") + (texture.Depth > 1 ? $", depth {texture.Depth}" : "")];
        float lineHeight = ImGui.GetTextLineHeightWithSpacing(), width = Box + 24f, height = Box + 24f + lines.Length * lineHeight + 8f;
        Vector2 min = (screen - new Vector2(width, height)) / 2f, max = min + new Vector2(width, height);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Area with { W = 0.97f }), 8f);
        draw.AddRect(min, max, ImGui.GetColorU32(Theme.Hex(0x6a6a6a)), 8f);
        Vector2 boxMin = min + new Vector2(12f), boxMax = boxMin + new Vector2(Box);
        draw.AddRectFilled(boxMin, boxMax, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        uint handle = renderer.TextureHandle(texture.Name);
        if (handle == 0)
        {
            string none = "No picture for this format";
            draw.AddText((boxMin + boxMax) / 2f - ImGui.CalcTextSize(none) / 2f, ImGui.GetColorU32(Theme.TextDim), none);
        }
        else
        {
            float aspect = texture.Height == 0 ? 1f : texture.Width / (float)texture.Height;
            Vector2 size = aspect >= 1f ? new Vector2(Box, Box / aspect) : new Vector2(Box * aspect, Box), at = (boxMin + boxMax) / 2f - size / 2f;
            draw.AddImage((IntPtr)handle, at, at + size);
        }

        float y = boxMax.Y + 8f;
        for (int i = 0; i < lines.Length; i++, y += lineHeight)
        {
            string text = Props.Elide(lines[i], Box);
            draw.AddText(new Vector2((min.X + max.X) / 2f - ImGui.CalcTextSize(text).X / 2f, y), ImGui.GetColorU32(i == 0 ? Theme.TextBright : Theme.TextDim), text);
        }
    }

    private void Textures(MaterialData material)
    {
        using Section section = Section.Begin($"Textures ({material.Textures.Count})");
        if (!section.Open) return;
        if (material.Textures.Count == 0) GeneralPage.Dim("No textures.");
        for (int slot = 0; slot < material.Textures.Count; slot++)
        {
            MaterialTexture texture = material.Textures[slot];
            ImGui.PushID(texture.Sampler);
            ImGui.AlignTextToFramePadding();
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(texture.Sampler);
            ImGui.PopStyleColor();
            if (ImGui.IsItemHovered() && SamplerHints.Find(texture.Sampler) is { } hint) Explain(hint);
            ImGui.SameLine(Theme.LabelWidth);
            // The slot's texture is chosen from the file's own, which is how a texture just added is plugged in; a name the file does not carry is kept as it is.
            ImGui.SetNextItemWidth(-1);
            // The list is as wide as its longest name plus the room for the tag of a game texture, so the tag never sits on a name.
            float listWidth = (state.Document?.Textures.Select(t => ImGui.CalcTextSize(t.Name).X).DefaultIfEmpty(0f).Max() ?? 0f) + ImGui.CalcTextSize(GameTag).X + 40f;
            ImGui.SetNextWindowSizeConstraints(new Vector2(MathF.Min(listWidth, ImGui.GetIO().DisplaySize.X - 40f), 0f), new Vector2(float.MaxValue, 360f));
            if (ImGui.BeginCombo("##slot", texture.Texture))
            {
                if (ImGui.Selectable("Show in Textures tab")) state.ShowTexture(texture.Texture);
                ImGui.Separator();
                TextureInfo? hovered = null;
                if (state.Selection.Material is { } picked && state.Document is { } document)
                    foreach (TextureInfo option in document.Textures)
                    {
                        if (ImGui.Selectable(option.Name, option.Name == texture.Texture) && option.Name != texture.Texture) state.Edit(new SetMaterialTexture(picked.Model, picked.Material, slot, option.Name));
                        if (ImGui.IsItemHovered()) hovered = option;
                        if (option.Shared)
                        {
                            Vector2 end = ImGui.GetItemRectMax();
                            ImGui.GetWindowDrawList().AddText(new Vector2(end.X - ImGui.CalcTextSize(GameTag).X - 8f, ImGui.GetItemRectMin().Y + 1f), ImGui.GetColorU32(Theme.TextDim), GameTag);
                        }
                    }

                if (hovered is { } look) FloatingTexture(look, texture.Sampler);
                ImGui.EndCombo();
            }

            ImGui.PopID();
        }
    }
}
