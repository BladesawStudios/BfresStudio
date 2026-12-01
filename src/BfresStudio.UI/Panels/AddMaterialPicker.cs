using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that browses every material of the game's models, to pick one to add to a model of the open file or to put in the place of one of its materials.</summary>
/// <remarks>
/// <see cref="MaterialPickerHeader"/> sits over three columns: <see cref="MaterialFacets"/>, <see cref="MaterialList"/> and <see cref="MaterialDetail"/>. <see cref="MaterialListing"/> decides what is
/// listed and <see cref="MaterialDestination"/> where the pick goes: added to the chosen object, or replacing a material (<see cref="OpenReplace"/>).
/// </remarks>
public sealed class AddMaterialPicker
{
    // The ### suffix keeps the popup's ID while its title changes.
    private const string PopupName = "###materialPicker";
    private const float DetailWidth = 360f, FacetWidth = 250f;

    private readonly StudioState _state;
    private readonly MaterialListing _listing = new();
    private readonly MaterialDestination _destination = new();
    private readonly MaterialPickerHeader _header;
    private readonly MaterialFacets _facets;
    private readonly MaterialList _list;
    private readonly MaterialDetail _detail;
    private readonly Dialog _window = new(Theme.PickerMinimum, Theme.PickerPadding);
    private bool _wanted;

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
        _wanted = true;
        _window.Away();
        _listing.Reset();
        _destination.Add(_state.Selection.Model);
    }

    public void OpenReplace(int model, int material)
    {
        Open();
        _destination.Replace(model, material);
    }

    private string Title => (_destination.Replaces ? "Replace Material" : "Add Material") + PopupName;

    public void Draw()
    {
        if (!_wanted) return;
        if (!_window.Begin(Title, ImGui.GetIO().DisplaySize, Theme.PickerDialog))
        {
            _wanted = false;
            return;
        }

        if (_state.Document is not { } document) ImGui.CloseCurrentPopup();
        else if (_state.Catalogue is not { } catalogue) Waiting();
        else Browse(document, catalogue);
        _window.End();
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

    private void Waiting()
    {
        Vector2 size = ImGui.GetContentRegionAvail();
        ImGui.Dummy(new Vector2(0, size.Y / 2f - 30f));
        MaterialList.Centered(_state.CatalogueStatus ?? "The game's materials have not been read: add the game's romfs folder in Preferences.", Theme.TextDim, size.X);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.SetCursorPosX((size.X - 90f) / 2f);
        if (ImGui.Button("Close", new Vector2(90, 0))) ImGui.CloseCurrentPopup();
    }

    private void Place(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (!_listing.HasPick(catalogue)) return;
        _state.Edit(_destination.Edit(document, catalogue, catalogue.Entries[_listing.Picked]));
        ImGui.CloseCurrentPopup();
    }
}
