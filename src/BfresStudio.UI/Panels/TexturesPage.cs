using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Textures tab: every texture the file carries as a grid of thumbnails to click, and the picked one at a larger size with its format, size and mip count.</summary>
/// <remarks>
/// The thumbnails are the images the viewport already uploaded, drawn with the channel sources the texture was stored with, so a map reads the way the game reads it. A texture that could not be
/// decoded (an array, a cube, a format without a decoder) shows its format in place of a picture. Selecting a texture from a material's texture link lands here too, and a right click on one opens <see cref="TextureFormatMenu"/>.
/// </remarks>
public sealed class TexturesPage(StudioState state, ViewportRenderer renderer)
{
    private const float Thumb = 72f;

    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        Grid(document);
        if (state.SelectedTexture < 0 || state.SelectedTexture >= document.Textures.Count) return;
        TextureInfo texture = document.Textures[state.SelectedTexture];
        Preview(texture);
        Detail(texture);
    }

    // A button that asks for a picture file, and whether to make it better than the game would have.
    private void AddRow(ModelDocument document)
    {
        ImGui.BeginDisabled(document.Editor is null);
        if (Flow.Button("Add Textures...", first: true)) state.RequestAddTexture();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Formats are picked from the names.");
        ImGui.BeginDisabled(document.Editor is null);
        if (Flow.Button("Add Game Files...")) state.RequestAddGameTextures();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Add .bntx or .txtg files from the game.");
        ReplaceButton(document);
        DeleteButton(document);
        int quality = state.TextureQualitySteps;
        // The slider and its label go beside the buttons when they fit, and take a line of their own when they do not; the bar shrinks to the room that is left after the label.
        float label = ImGui.CalcTextSize("Quality").X + ImGui.GetStyle().ItemInnerSpacing.X;
        Flow.Next(80f + label);
        ImGui.SetNextItemWidth(MathF.Max(80f, MathF.Min(130f, ImGui.GetContentRegionAvail().X - label)));
        if (ImGui.SliderInt("Quality", ref quality, TextureQuality.Lowest, TextureQuality.Highest, TextureQuality.Describe(quality))) state.TextureQualitySteps = TextureQuality.Clamp(quality);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Higher is sharper and bigger.");
        ExportRow(document);
        ImGui.Dummy(new Vector2(0, 2));
    }

    // Asks for a picture to put in the picked texture's place.
    private void ReplaceButton(ModelDocument document)
    {
        TextureInfo? picked = Picked(document);
        string? why = document.Editor is null ? "This file cannot be edited." : picked is null ? "Pick a texture first."
            : picked.Depth > 1 || picked.ArrayLength > 1 ? "This texture holds layers, which one picture cannot replace." : null;
        Flow.Next(Flow.ButtonWidth("Replace Selected..."));
        ImGui.BeginDisabled(why is not null);
        if (ImGui.Button("Replace Selected...") && picked is not null) state.RequestReplaceTexture(picked.Name);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(why ?? "Swaps the picture, keeps the name.");
    }

    private TextureInfo? Picked(ModelDocument document) => state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count ? document.Textures[state.SelectedTexture] : null;

    // Removes the picked texture from the list and clears the material slots that name it. A texture of the game's files only loses its references here; those files are never touched.
    private void DeleteButton(ModelDocument document)
    {
        TextureInfo? picked = Picked(document);
        int users = picked is null ? 0 : document.Models.SelectMany(m => m.Materials).Sum(m => m.Textures.Count(t => t.Texture == picked.Name));
        string? why = document.Editor is null ? "This file cannot be edited." : picked is null ? "Pick a texture first." : null;
        Flow.Next(Flow.ButtonWidth("Delete Selected"));
        ImGui.BeginDisabled(why is not null);
        if (ImGui.Button("Delete Selected") && picked is not null)
        {
            state.SelectedTexture = -1;
            state.Edit(new DeleteTexture(picked.Name));
        }

        ImGui.EndDisabled();
        string? tip = why ?? (users == 0 ? null : $"Clears {Words.Count(users, "material slot")}.");
        if (tip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(tip);
    }

    private bool _exportAll;

    // Writes this file's textures out as image files: the picked one or all of them.
    private void ExportRow(ModelDocument document)
    {
        bool picked = state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count;
        bool carried = picked && !document.Textures[state.SelectedTexture].Shared;
        ImGui.BeginDisabled(document.Editor is null || !carried);
        if (Flow.Button("Export Selected...", first: true)) { _exportAll = false; ImGui.OpenPopup("export kind"); }
        ImGui.EndDisabled();
        if (picked && !carried && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Game textures can't be exported here.");
        ImGui.BeginDisabled(document.Editor is null || document.Textures.Count == 0);
        if (Flow.Button("Export All...")) { _exportAll = true; ImGui.OpenPopup("export kind"); }
        ImGui.EndDisabled();
        ExportKinds();
    }

    // Which kind of image file to write, asked when an export button is pressed, with what each kind is for.
    private void ExportKinds()
    {
        if (!PopupMenu.Begin("export kind")) return;
        ImGui.TextDisabled(_exportAll ? "Export all textures as" : "Export the selected texture as");
        ImGui.Separator();
        if (PopupMenu.Item("PNG, as the game shows it", "For editing.")) Export(ImageFileKind.Png);
        if (PopupMenu.Item("PNG, channels as stored", "Raw channels, for packed maps.")) Export(ImageFileKind.PngStored);
        if (PopupMenu.Item("DDS, every mip level", "Keeps the stored format.")) Export(ImageFileKind.Dds);
        PopupMenu.End();
    }

    private void Export(ImageFileKind kind)
    {
        state.ImageKind = kind;
        state.RequestExportImages(_exportAll);
    }

    private void Grid(ModelDocument document)
    {
        using Section section = Section.Begin($"Textures ({document.Textures.Count})");
        if (!section.Open) return;
        AddRow(document);
        if (document.Textures.Count == 0)
        {
            GeneralPage.Dim("This file carries no textures.");
            return;
        }

        float width = ImGui.GetContentRegionAvail().X - 4f, gap = 6f;
        int columns = Math.Max(1, (int)((width + gap) / (Thumb + gap)));
        float side = MathF.Floor((width - gap * (columns - 1)) / columns);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        ModelEdit? chosen = null;
        for (int i = 0; i < document.Textures.Count; i++)
        {
            if (i % columns != 0) ImGui.SameLine(0f, gap);
            chosen = Tile(draw, document.Textures[i], i, side) ?? chosen;
        }

        if (chosen is not null) state.Edit(chosen);
    }

    private ModelEdit? Tile(ImDrawListPtr draw, TextureInfo texture, int index, float side)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(side);
        bool clicked = ImGui.InvisibleButton($"##texture{index}", new Vector2(side));
        bool hot = ImGui.IsItemHovered(), picked = index == state.SelectedTexture;
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right)) state.SelectedTexture = index;
        ModelEdit? chosen = TextureFormatMenu.Draw(state, texture, index);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        Image(draw, texture, min, max, 4f);
        if (picked) draw.AddRect(min, max, ImGui.GetColorU32(Theme.Accent), Theme.WidgetRounding, ImDrawFlags.None, 2f);
        else if (hot) draw.AddRect(min, max, ImGui.GetColorU32(Theme.Hex(0x6a6a6a)), Theme.WidgetRounding, ImDrawFlags.None, 1f);
        if (texture.Shared) draw.AddText(min + new Vector2(5f, 3f), ImGui.GetColorU32(Theme.TextDim), "Game file");
        if (hot) ImGui.SetTooltip($"{texture.Name}\n{texture.Width} x {texture.Height}  {texture.Format}" + (texture.Shared ? "\nGame texture" : texture.Stored is null ? "" : "\nRight-click to change the format"));
        if (clicked) state.SelectedTexture = picked ? -1 : index;
        return chosen;
    }

    // The picture fitted into the box with its aspect kept; a texture with no decoded image shows its format instead.
    private void Image(ImDrawListPtr draw, TextureInfo texture, Vector2 min, Vector2 max, float inset)
    {
        uint handle = renderer.TextureHandle(texture.Name);
        Vector2 box = max - min - new Vector2(inset * 2f);
        if (handle == 0)
        {
            string text = Props.Elide(texture.Format, box.X);
            draw.AddText((min + max) / 2f - ImGui.CalcTextSize(text) / 2f, ImGui.GetColorU32(Theme.TextDim), text);
            return;
        }

        float aspect = texture.Height == 0 ? 1f : texture.Width / (float)texture.Height;
        Vector2 size = aspect >= 1f ? new Vector2(box.X, box.X / aspect) : new Vector2(box.Y * aspect, box.Y);
        Vector2 at = (min + max) / 2f - size / 2f;
        draw.AddImage((IntPtr)handle, at, at + size);
    }

    private void Preview(TextureInfo texture)
    {
        using Section section = Section.Begin("Preview");
        if (!section.Open) return;
        float room = ImGui.GetContentRegionAvail().X - 8f;
        float aspect = texture.Height == 0 ? 1f : texture.Width / (float)texture.Height, height = Math.Clamp(room / Math.Max(aspect, 0.1f), 60f, 360f);
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(room, height);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        Image(draw, texture, min, max, 0f);
        ImGui.Dummy(new Vector2(room, height));
    }

    private static void Detail(TextureInfo texture)
    {
        using Section section = Section.Begin("Details");
        if (!section.Open) return;
        Props.Clipped("Name", texture.Name);
        if (texture.Shared) Note.Draw("Game texture: replacing it changes every model that uses it.", Theme.Warn);
        Props.Value("Format", texture.Format);
        if (texture.Source is { } source) Props.Value("Chosen", source.HasAutomatic && source.Plan == source.Base ? "automatically" : "by hand");
        Props.Value("Size", $"{texture.Width} x {texture.Height}");
        if (texture.Depth > 1) Props.Value("Depth", texture.Depth.ToString());
        if (texture.ArrayLength > 1) Props.Value("Array Length", texture.ArrayLength.ToString());
        Props.Value("Mip Levels", texture.MipCount.ToString());
    }
}
