using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Textures tab: every texture the file carries as a grid of thumbnails to click, and the picked one at a larger size with its format, size and mip count.</summary>
/// <remarks>
/// Thumbnails reuse viewport textures with stored channel sources. Undecodable ones show their format. A material's texture link lands here, and right click opens <see cref="TextureFormatMenu"/>.
/// </remarks>
public sealed class TexturesPage(StudioState state, ViewportRenderer renderer)
{
    private const float Thumb = 72f;
    private readonly TextureLayerPreview _layers = new(state);

    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        Grid(document);
        float details = ImGui.GetCursorScreenPos().Y;
        if (state.SelectedTexture < 0 || state.SelectedTexture >= document.Textures.Count) return;
        TextureInfo texture = document.Textures[state.SelectedTexture];
        Preview(document, texture);
        Detail(texture);
        if (EmptySpace.Clicked(details, ImGui.GetCursorScreenPos().Y)) state.SelectedTexture = -1;
    }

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
        LayeredButton(document);
        ReplaceButton(document);
        DeleteButton(document);
        int quality = state.TextureQualitySteps;
        float label = ImGui.CalcTextSize("Quality").X + ImGui.GetStyle().ItemInnerSpacing.X;
        Flow.Next(80f + label);
        ImGui.SetNextItemWidth(MathF.Max(80f, MathF.Min(130f, ImGui.GetContentRegionAvail().X - label)));
        if (ImGui.SliderInt("Quality", ref quality, TextureQuality.Lowest, TextureQuality.Highest, TextureQuality.Describe(quality))) state.TextureQualitySteps = TextureQuality.Clamp(quality);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Higher is sharper and bigger.");
        ExportRow(document);
        ImGui.Dummy(new Vector2(0, 2));
    }

    private void LayeredButton(ModelDocument document)
    {
        ImGui.BeginDisabled(document.Editor is null);
        if (Flow.Button("Add Layered...")) ImGui.OpenPopup("layered kind");
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Make an array, cube map or 3D texture from several pictures.");
        if (!PopupMenu.Begin("layered kind")) return;
        ImGui.TextDisabled("Make from several pictures");
        ImGui.Separator();
        if (PopupMenu.Item("Array", "Layers, which a material or the game picks one of.")) state.RequestAddLayered(LayeredKind.Array);
        if (PopupMenu.Item("Cube map", "Six pictures, in the order +X, -X, +Y, -Y, +Z, -Z.")) state.RequestAddLayered(LayeredKind.Cube);
        if (PopupMenu.Item("3D texture", "Slices of a volume. It has one mip level.")) state.RequestAddLayered(LayeredKind.Volume);
        PopupMenu.End();
    }

    private void ReplaceButton(ModelDocument document)
    {
        TextureInfo? picked = Picked(document);
        string? why = document.Editor is null ? "This file cannot be edited." : picked is null ? "Pick a texture first."
            : picked.Depth > 1 ? "This texture is a volume, which one picture cannot replace." : null;
        Flow.Next(Flow.ButtonWidth("Replace Selected..."));
        ImGui.BeginDisabled(why is not null);
        if (ImGui.Button("Replace Selected...") && picked is not null) state.RequestReplaceTexture(picked.Name);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(why ?? (picked!.Layered ? $"Swaps the picture of layer {_layers.Layer(picked)}, keeps the rest." : "Swaps the picture, keeps the name."));
    }

    private TextureInfo? Picked(ModelDocument document) => state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count ? document.Textures[state.SelectedTexture] : null;

    // Game texture files only lose their references; the files aren't touched.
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

    private void ExportRow(ModelDocument document)
    {
        bool picked = Picked(document) is not null;
        ImGui.BeginDisabled(document.Editor is null || !picked);
        if (Flow.Button("Export Selected...", first: true)) { _exportAll = false; ImGui.OpenPopup("export kind"); }
        ImGui.EndDisabled();
        if (!picked && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Pick a texture first.");
        ImGui.BeginDisabled(document.Editor is null || document.Textures.Count == 0);
        if (Flow.Button("Export All...")) { _exportAll = true; ImGui.OpenPopup("export kind"); }
        ImGui.EndDisabled();
        ExportKinds();
    }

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
        Thumbnail.Back(draw, min, max);
        Image(draw, texture, min, max, 4f);
        Thumbnail.Outline(draw, min, max, picked, hot);
        if (texture.Shared) draw.AddText(min + new Vector2(5f, 3f), ImGui.GetColorU32(Theme.TextDim), "Shared");
        if (hot) ImGui.SetTooltip($"{texture.Name}\n{texture.Width} x {texture.Height}  {texture.Format}" + (texture.Shared ? "\nGame texture" : "") + (texture.Stored is null ? "" : "\nRight-click to change the format"));
        if (clicked) state.SelectedTexture = picked ? -1 : index;
        return chosen;
    }

    // A texture with no decoded image shows its format.
    private void Image(ImDrawListPtr draw, TextureInfo texture, Vector2 min, Vector2 max, float inset, uint? shown = null)
    {
        uint handle = shown ?? renderer.TextureHandle(texture.Name);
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

    private void Preview(ModelDocument document, TextureInfo texture)
    {
        using Section section = Section.Begin("Preview");
        if (!section.Open) return;
        if (texture.Steps > 1) _layers.Slider(texture);
        float room = ImGui.GetContentRegionAvail().X - 8f;
        float aspect = texture.Height == 0 ? 1f : texture.Width / (float)texture.Height, height = Math.Clamp(room / Math.Max(aspect, 0.1f), 60f, 360f);
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(room, height);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        Image(draw, texture, min, max, 0f, texture.Steps > 1 ? _layers.Handle(document, texture, renderer) : null);
        ImGui.Dummy(new Vector2(room, height));
    }

    private void Detail(TextureInfo texture)
    {
        using Section section = Section.Begin("Details");
        if (!section.Open) return;
        if (texture.Shared || state.Document?.Editor is null) Props.Clipped("Name", texture.Name);
        else if (Props.Editable("Name", $"textureName{texture.Name}", texture.Name) is { } name) state.Edit(new RenameTexture(texture.Name, name));
        if (texture.Shared) Note.Draw("Game texture: changes show on every model that uses it.", Theme.Warn);
        Props.Value("Format", texture.Format);
        if (texture.Source is { } source) Props.Value("Chosen", source.HasAutomatic && source.Plan == source.Base ? "automatically" : "by hand");
        Props.Value("Size", $"{texture.Width} x {texture.Height}");
        if (texture.Depth > 1) Props.Value("Depth", texture.Depth.ToString());
        if (texture.ArrayLength > 1) Props.Value("Array Length", texture.ArrayLength.ToString());
        Props.Value("Mip Levels", texture.MipCount.ToString());
    }
}
