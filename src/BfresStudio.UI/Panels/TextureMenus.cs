using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Add, Import and Export buttons of the Textures tab, each a button that drops a menu down.</summary>
/// <remarks>The menu opens under its button, and an item it cannot do yet, such as exporting with nothing picked, is greyed out.</remarks>
internal sealed class TextureMenus(StudioState state)
{
    public void Add(ModelDocument document)
    {
        if (!DropMenu.Begin("Add", "add", document.Editor is null, first: true)) return;
        if (PopupMenu.Item("Pictures...", "Formats are picked from the names.")) state.RequestAddTexture();
        if (PopupMenu.Item("Array", "Layers, which a material or the game picks one of.")) state.RequestAddLayered(LayeredKind.Array);
        if (PopupMenu.Item("Cube map", "Six pictures, in the order +X, -X, +Y, -Y, +Z, -Z.")) state.RequestAddLayered(LayeredKind.Cube);
        if (PopupMenu.Item("3D texture", "Slices of a volume. It has one mip level.")) state.RequestAddLayered(LayeredKind.Volume);
        PopupMenu.End();
    }

    public void Import(ModelDocument document)
    {
        if (!DropMenu.Begin("Import", "import", document.Editor is null)) return;
        if (PopupMenu.Item("Game Files...", "Add .bntx or .txtg files from the game.")) state.RequestAddGameTextures();
        PopupMenu.End();
    }

    public void Export(ModelDocument document, bool picked)
    {
        if (!DropMenu.Begin("Export", "export", document.Editor is null || document.Textures.Count == 0)) return;
        Kinds("Selected texture", false, !picked);
        ImGui.Separator();
        Kinds("All textures", true, false);
        PopupMenu.End();
    }

    private void Kinds(string title, bool all, bool disabled)
    {
        ImGui.TextDisabled(title);
        ImGui.BeginDisabled(disabled);
        if (PopupMenu.Item("PNG, as the game shows it", "For editing.")) Send(ImageFileKind.Png, all);
        if (PopupMenu.Item("PNG, channels as stored", "Raw channels, for packed maps.")) Send(ImageFileKind.PngStored, all);
        if (PopupMenu.Item("DDS, every mip level", "Keeps the stored format.")) Send(ImageFileKind.Dds, all);
        ImGui.EndDisabled();
    }

    private void Send(ImageFileKind kind, bool all)
    {
        state.ImageKind = kind;
        state.RequestExportImages(all);
    }
}
