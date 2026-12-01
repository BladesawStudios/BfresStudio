using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The top of the Add Material window: the search box, the choice of where the pick goes, and how many materials are listed.</summary>
/// <remarks>
/// The choice is of an object to add to, or of a material to replace once one is meant to be replaced; a file of several models has the model chosen first. Only compatible is off the table while no object
/// takes the material.
/// </remarks>
internal sealed class MaterialPickerHeader(StudioState state, MaterialListing listing, MaterialDestination destination)
{
    public void Draw(ModelDocument document, MaterialCatalogue catalogue, MaterialPlacement meant)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float targetWidth = MathF.Min(290f, width * 0.3f);
        float modelWidth = document.Models.Count > 1 ? MathF.Min(220f, width * 0.2f) : 0f;
        ImGui.SetNextItemWidth(MathF.Max(120f, width - 160f - targetWidth - 10f - (modelWidth > 0f ? modelWidth + 8f : 0f)));
        ImGui.InputTextWithHint("##filter", "Search materials and models   (@model  #shader)", ref listing.Filter, 128);
        ImGui.SameLine();
        // Another model has other objects and materials than what was meant a moment ago.
        if (modelWidth > 0f && ModelChoice(document, modelWidth)) meant = destination.Settle(document, state.Selection.Shapes);
        ImGui.SetNextItemWidth(targetWidth);
        if (meant.Replaces) ReplacedChoice(document, meant.Replaced);
        else ObjectChoice(destination.In(document));
        ImGui.SameLine();
        bool unknown = meant.SkinCounts is null;
        ImGui.BeginDisabled(unknown);
        bool only = listing.OnlyCompatible && !unknown;
        if (ImGui.Checkbox("Only compatible", ref only)) listing.OnlyCompatible = only;
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(unknown ? "No object takes the material, so every material counts." : "Hide the materials the game does not have for objects with this many bones per vertex.");
        ImGui.EndDisabled();
        Counts(catalogue, meant);
        ImGui.Dummy(new Vector2(0, 6));
    }

    private void Counts(MaterialCatalogue catalogue, MaterialPlacement meant)
    {
        string game = state.CatalogueGame switch { ShadedGame.Botw => "Breath of the Wild", ShadedGame.Totk => "Tears of the Kingdom", ShadedGame.Oot => "Ocarina of Time", _ => "The game" };
        string subject = meant.Shapes.Count == 1 ? meant.Shapes[0].Name : $"all {meant.Shapes.Count} objects";
        bool all = meant.SkinCounts is null || listing.OnlyCompatible;
        GeneralPage.Dim($"{game}: {listing.Matches.Count:N0} of {catalogue.Entries.Count:N0} materials" + (all ? "." : $", {listing.Matches.Count(m => m.Compatible):N0} can draw {subject}."));
    }

    // True when another model was picked this frame.
    private bool ModelChoice(ModelDocument document, float width)
    {
        int model = destination.Model;
        bool changed = ModelCombo.Draw(document, ref model, "##model", width);
        if (changed) destination.Move(model);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The model of the file the material is for.");
        ImGui.SameLine();
        return changed;
    }

    private void ObjectChoice(ModelData model)
    {
        int target = destination.Target;
        if (ImGui.BeginCombo("##target", (uint)target < (uint)model.Shapes.Count ? $"For: {model.Shapes[target].Name}" : "For: no object"))
        {
            for (int i = 0; i < model.Shapes.Count; i++)
                if (ImGui.Selectable($"{model.Shapes[i].Name}##t{i}", i == destination.Target)) destination.Target = i;
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The object the material is for. What a material needs from the vertex data depends on the object, so only the materials this object can be drawn with count as compatible.");
    }

    private void ReplacedChoice(ModelDocument document, int replaced)
    {
        ModelData model = destination.In(document);
        if (ImGui.BeginCombo("##replacing", $"Replace: {model.Materials[replaced].Name}"))
        {
            for (int i = 0; i < model.Materials.Count; i++)
                if (ImGui.Selectable($"{model.Materials[i].Name}##r{i}", i == replaced)) destination.ChooseReplaced(document, i);
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The material whose place the picked one takes. Only the materials its objects can be drawn with count as compatible.");
    }
}
