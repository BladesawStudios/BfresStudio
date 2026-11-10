using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Textures tab: the textures the file carries as a list, and the picked one's format, size and mip count.</summary>
/// <remarks>Only the stored description is shown; the pixels are not decoded.</remarks>
public sealed class TexturesPage(StudioState state)
{
    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        List(document);
        if (state.SelectedTexture >= 0 && state.SelectedTexture < document.Textures.Count) Detail(document.Textures[state.SelectedTexture]);
    }

    private void List(ModelDocument document)
    {
        using Section section = Section.Begin($"Textures ({document.Textures.Count})");
        if (!section.Open) return;
        for (int i = 0; i < document.Textures.Count; i++)
            if (ImGui.Selectable(document.Textures[i].Name + "##texture" + i, i == state.SelectedTexture)) state.SelectedTexture = i;
        if (document.Textures.Count == 0) GeneralPage.Dim("This file carries no textures.");
    }

    private static void Detail(TextureInfo texture)
    {
        using Section section = Section.Begin("Details");
        if (!section.Open) return;
        Props.Clipped("Name", texture.Name);
        Props.Value("Format", texture.Format);
        Props.Value("Size", $"{texture.Width} x {texture.Height}");
        if (texture.Depth > 1) Props.Value("Depth", texture.Depth.ToString());
        if (texture.ArrayLength > 1) Props.Value("Array Length", texture.ArrayLength.ToString());
        Props.Value("Mip Levels", texture.MipCount.ToString());
    }
}
