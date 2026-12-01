using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the objects of a picked glTF file are seen next to the model they would join or replace, chosen, given materials and bound to the model.</summary>
/// <remarks>
/// The file is read again whenever a setting that changes how it is read changes. Nothing touches the model until Import, which is one edit, so one undo takes it all back.
/// </remarks>
public sealed class ModelImportDialog(StudioState state, ViewportRenderer renderer) : IDisposable
{
    private const string Title = "Import Model";
    private static readonly string[] Turns = ["Not turned", "Turn +90 degrees about X", "Turn -90 degrees about X", "Turn 180 degrees about X"];

    private readonly ModelImportPreview _preview = new(renderer);
    private ModelImportChoices? _choices;
    private bool _opened;

    public void Dispose() => _preview.Dispose();

    public void Draw(System.Numerics.Vector2 window)
    {
        ModelExchange exchange = state.ModelExchange;
        if (exchange.Pending is not { } source || state.Document is not { Models.Count: > 0 } document)
        {
            _opened = false;
            exchange.Pending = null;
            _choices = null;
            return;
        }

        if (!ReferenceEquals(_choices?.Source, source))
        {
            _choices = new ModelImportChoices(source, exchange.Adding, state.Selection.Model);
            _preview.Forget();
        }

        if (!Modal.Begin(Title, ref _opened, window, Theme.ModelImportDialog))
        {
            exchange.Pending = null;
            return;
        }

        ModelImportChoices choices = _choices;
        choices.Read(document);
        GeneralPage.Dim(source.Path);
        Reading(document, choices);
        // A change made just now is read before anything is said about it.
        choices.Read(document);
        ModelData model = document.Models[choices.Model];
        if (choices.Error is { } error) ImGui.TextColored(Theme.Bad, error);
        else if (choices.Imported is { } imported)
        {
            Doing(choices, imported, model);
            _preview.Draw(document, choices);
            ModelImportMeshes.Draw(model, choices, Theme.DialogButtonRow);
        }

        Footer(choices, model);
        Modal.End();
    }

    // The model the file is for, and the settings that change how it is read.
    private static void Reading(ModelDocument document, ModelImportChoices choices)
    {
        ModelCombo.Draw(document, ref choices.Model);
        ImGui.SetNextItemWidth(Flow.Fit(Theme.ComboWidth));
        ImGui.Combo("Turn", ref choices.Turn, Turns, Turns.Length);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Flow.Fit(Theme.NumberWidth));
        ImGui.InputFloat("Scale", ref choices.Scale, 0f, 0f, "%.4g");
        if (choices.Scale <= 0f) choices.Scale = 1f;

        ImGui.Separator();
    }

    // What the import does to the model, and the file's notes.
    private static void Doing(ModelImportChoices choices, ImportedModel imported, ModelData model)
    {
        ImGui.BeginDisabled(choices.Replace);
        bool removing = choices.Replace || choices.RemoveObjects;
        if (ImGui.Checkbox("Replace objects", ref removing)) choices.RemoveObjects = removing;
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Deletes the model's objects first, so the file's meshes take their place. Off, the meshes are added to what is there. Replacing the skeleton always replaces the objects too. One undo brings everything back.");
        if (imported.Bones.Count > 0)
        {
            ImGui.SameLine();
            ImGui.Checkbox("Replace skeleton", ref choices.Replace);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Makes the file's bones the model's skeleton and skins the chosen meshes to them. Animations and attachments that name the old bones will not match. One undo brings the old skeleton back.");
        }

        bool bindable = imported.Bones.Count > 0 && model.Skeleton.Count > 0 && !choices.Replace;
        if (bindable)
        {
            ImGui.SameLine();
            ImGui.Checkbox("Bind to this model's skeleton", ref choices.Bind);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Skinned meshes get the weights of the bones of this model that have the same names. Off, every mesh rides one bone, as it was exported.");
        }

        if (model.Shapes.Any(s => s.Levels is { Count: > 0 }))
        {
            ImGui.Checkbox("Make detail levels", ref choices.MakeLevels);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Gives each new object simpler versions for the game to draw from far off: as many as the object it replaces has, or else as many as most of the model's objects have. Off, it looks the same at every distance.");
        }

        if (choices.Replace) ImGui.TextColored(Theme.Warn, $"The model's {model.Shapes.Count} object(s) and {model.Skeleton.Count} bone(s) will be replaced by the file's {imported.Bones.Count} bone(s).");
        else if (choices.Skinned(model)) Unmatched(imported, model);
        else if (model.Skeleton.Count > 0)
        {
            ImGui.SetNextItemWidth(Flow.Fit(Theme.ComboWidth));
            string[] bones = [.. model.Skeleton.Select(b => b.Name)];
            choices.RigidBone = Math.Clamp(choices.RigidBone, 0, bones.Length - 1);
            ImGui.Combo("Meshes ride bone", ref choices.RigidBone, bones, bones.Length);
        }

        ImGui.PushTextWrapPos(0f);
        GeneralPage.Dim(string.Join(' ', imported.Notes));
        ImGui.PopTextWrapPos();
    }

    private static void Unmatched(ImportedModel imported, ModelData model)
    {
        if (ModelImport.UnmatchedBones(model, imported) is not { Count: > 0 } missing) return;
        ImGui.TextColored(Theme.Warn, $"{missing.Count} bone(s) of the file are not in this model and give no weight: {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? ", ..." : "")}");
    }

    private void Footer(ModelImportChoices choices, ModelData model)
    {
        int picked = choices.Imported is null ? 0 : choices.Meshes.Length;
        bool rideable = model.Skeleton.Count > 0 || choices.Replace;
        bool same = picked > 0 && !choices.Changes(model);
        ImGui.BeginDisabled(picked == 0 || same || model.Materials.Count == 0 || !rideable);
        if (ImGui.Button($"Import {picked} Object{(picked == 1 ? "" : "s")}", Theme.DialogWideButton))
        {
            state.Edit(choices.Edit(model));
            state.ModelExchange.Pending = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            state.ModelExchange.Pending = null;
            ImGui.CloseCurrentPopup();
        }

        if (model.Materials.Count == 0 || !rideable)
        {
            ImGui.SameLine();
            GeneralPage.Dim(model.Materials.Count == 0 ? "The model needs a material first (Materials > Add Material)." : "The model has no bones for the objects to ride.");
        }
        else if (same)
        {
            ImGui.SameLine();
            GeneralPage.Dim(Enumerable.Range(0, choices.Include.Length).Any(choices.Relit) ? "Only normals differ from the model's. Tick the meshes whose normals to take." : "The file is the model as it already is, so there is nothing to import.");
        }
    }
}
