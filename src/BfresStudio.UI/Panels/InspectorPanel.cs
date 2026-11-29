using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the right: a header, folder tabs for General, Materials, Textures and Animations, and the page of the active tab.</summary>
/// <remarks>The active tab is kept in the state so other panels can switch to it, for example a material's texture link opens the textures tab. Each page is its own class.</remarks>
public sealed class InspectorPanel(StudioState state, ViewportRenderer renderer)
{
    private static readonly string[] Names = ["General", "Materials", "Textures", "Animations"];

    private readonly GeneralPage _general = new(state);
    private readonly MaterialsPage _materials = new(state, renderer);
    private readonly TexturesPage _textures = new(state, renderer);
    private readonly AnimationsPage _animations = new(state);

    public void Draw(Rect rect)
    {
        Area.Begin("Inspector", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Properties");
        Area.EndHeader();

        int tab = (int)state.Tab;
        if (FolderTabs.Begin(Names, ref tab)) state.Tab = (InspectorTab)tab;
        FolderTabs.BeginPage("inspector page");
        switch (state.Tab)
        {
            case InspectorTab.General: _general.Draw(); break;
            case InspectorTab.Materials: _materials.Draw(); break;
            case InspectorTab.Textures: _textures.Draw(); break;
            default: _animations.Draw(); break;
        }

        FolderTabs.EndPage();
        Area.End();
    }
}
