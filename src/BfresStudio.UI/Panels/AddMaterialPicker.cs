using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that browses every material of the game's models, to pick one to add to a model of the open file or to put in the place of one of its materials.</summary>
/// <remarks>
/// A header (<see cref="MaterialPickerHeader"/>) says what is searched for and where the pick goes, over three columns: the textures and models to narrow by (<see cref="MaterialFacets"/>), the materials
/// (<see cref="MaterialList"/>), and everything about the picked one with the button that takes it (<see cref="MaterialDetail"/>). What is listed is a <see cref="MaterialListing"/> and where the pick goes a
/// <see cref="MaterialDestination"/>.
/// The window adds a material to the object chosen at the top, or, opened to replace one (<see cref="OpenReplace"/>), puts the picked material in that one's place.
/// </remarks>
public sealed class AddMaterialPicker
{
    // What follows ### names the popup, so its title can say what it is doing.
    private const string PopupName = "###materialPicker";
    private const float DetailWidth = 360f, FacetWidth = 250f;

    private readonly StudioState _state;
    private readonly MaterialListing _listing = new();
    private readonly MaterialDestination _destination = new();
    private readonly MaterialPickerHeader _header;
    private readonly MaterialFacets _facets;
    private readonly MaterialList _list;
    private readonly MaterialDetail _detail;
    private bool _wantOpen;

    public AddMaterialPicker(StudioState state, FrameImage images)
    {
        _state = state;
        _header = new MaterialPickerHeader(state, _listing, _destination);
        _facets = new MaterialFacets(_listing);
        _list = new MaterialList(state, _listing, _destination, Place);
        _detail = new MaterialDetail(_listing, _destination, new MaterialPicture(state, images, _destination), Place);
    }

    public void Open()
    {
        _wantOpen = true;
        _listing.Reset();
        _destination.Add(_state.Selection.Model);
    }

    // Opens the window to put the picked material in the place of one a model has.
    public void OpenReplace(int model, int material)
    {
        Open();
        _destination.Replace(model, material);
    }

    private string Title => (_destination.Replaces ? "Replace Material" : "Add Material") + PopupName;

    public void Draw()
    {
        if (_wantOpen)
        {
            ImGui.OpenPopup(Title);
            _wantOpen = false;
        }

        Vector2 display = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowSize(new Vector2(Flow.Window(1240, display.X), Flow.Window(720, display.Y)), ImGuiCond.Appearing);
        ImGui.SetNextWindowSizeConstraints(new Vector2(Flow.Window(900, display.X), Flow.Window(480, display.Y)), new Vector2(float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12));
        bool open = true;
        if (!ImGui.BeginPopupModal(Title, ref open))
        {
            ImGui.PopStyleVar();
            return;
        }

        if (_state.Document is not { } document)
        {
            ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
            ImGui.PopStyleVar();
            return;
        }

        if (_state.Catalogue is not { } catalogue) Waiting();
        else Browse(document, catalogue);
        if (ImGui.IsKeyPressed(ImGuiKey.Escape) && !ImGui.IsAnyItemActive()) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
        ImGui.PopStyleVar();
    }

    private void Browse(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (_listing.Read(catalogue)) _facets.Read(catalogue);
        MaterialPlacement meant = _destination.Settle(document, _state.Selection.Shapes);
        _listing.Refresh(meant.SkinCounts, meant.Attributes);
        _header.Draw(document, catalogue, meant);
        float body = ImGui.GetContentRegionAvail().Y;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 0));
        ImGui.BeginChild("facets", new Vector2(FacetWidth, body), ImGuiChildFlags.None);
        _facets.Draw();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("materials", new Vector2(ImGui.GetContentRegionAvail().X - DetailWidth - 8f, body), ImGuiChildFlags.None);
        _list.Draw(document, catalogue);
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("detail", new Vector2(0, body), ImGuiChildFlags.None);
        _detail.Draw(document, catalogue);
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    // Until the game's materials are read there is nothing to browse; the status says how far it is, or what to add.
    private void Waiting()
    {
        Vector2 size = ImGui.GetContentRegionAvail();
        ImGui.Dummy(new Vector2(0, size.Y / 2f - 30f));
        MaterialList.Centered(_state.CatalogueStatus ?? "The game's materials have not been read: add the game's romfs folder in Preferences.", Theme.TextDim, size.X);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.SetCursorPosX((size.X - 90f) / 2f);
        if (ImGui.Button("Close", new Vector2(90, 0))) ImGui.CloseCurrentPopup();
    }

    // Puts the picked material where it is meant to go, and closes the window.
    private void Place(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (!_listing.HasPick(catalogue)) return;
        _state.Edit(_destination.Edit(document, catalogue, catalogue.Entries[_listing.Picked]));
        ImGui.CloseCurrentPopup();
    }
}
