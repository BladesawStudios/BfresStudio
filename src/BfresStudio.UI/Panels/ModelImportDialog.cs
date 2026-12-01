using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the objects of a picked glTF file are seen next to the model they would join or replace, chosen, given materials and bound to the model.</summary>
/// <remarks>
/// The file is read again whenever a setting that changes how it is read changes. Nothing touches the model until Import, which is one edit, so one undo takes it all back. The pictures take the height the
/// rest leaves, and the list of meshes as much as its rows need, up to a share of the window.
/// </remarks>
public sealed class ModelImportDialog(StudioState state, ViewportRenderer renderer) : IDisposable
{
    private static readonly string[] Turns = ["Not turned", "Turn +90 degrees about X", "Turn -90 degrees about X", "Turn 180 degrees about X"];

    private readonly ModelImportPreview _preview = new(renderer);
    private readonly Dialog _window = new(Theme.ModelImportMinimum);
    private ModelImportChoices? _choices;

    public void Dispose() => _preview.Dispose();

    public void Draw(Vector2 window)
    {
        ModelExchange exchange = state.ModelExchange;
        if (exchange.Pending is not { } source || state.Document is not { Models.Count: > 0 } document)
        {
            _window.Away();
            exchange.Pending = null;
            _choices = null;
            return;
        }

        if (!ReferenceEquals(_choices?.Source, source))
        {
            _choices = new ModelImportChoices(source, exchange.Adding, state.Selection.Model);
            _preview.Forget();
        }

        if (!_window.Begin("Import Model", window, Theme.ModelImportDialog))
        {
            exchange.Pending = null;
            return;
        }

        ModelImportChoices choices = _choices;
        choices.Read(document);
        FilePath.Draw(source.Path);
        Reading(document, choices);
        // A change made just now is read before anything is said about it.
        choices.Read(document);
        ModelData model = document.Models[choices.Model];
        if (choices.Error is { } error) Note.Draw(error, Theme.Bad);
        else if (choices.Imported is { } imported)
        {
            Doing(choices, imported, model);
            float list = ModelImportMeshes.Height(imported.Meshes.Count, ImGui.GetContentRegionAvail().Y);
            _preview.Draw(document, choices, list + Theme.DialogButtonRow);
            ModelImportMeshes.Draw(model, choices, Theme.DialogButtonRow);
        }

        Footer(choices, model);
        _window.End();
    }

    // The model the file is for, and the settings that change how it is read.
    private static void Reading(ModelDocument document, ModelImportChoices choices)
    {
        ModelCombo.Row(document, ref choices.Model);
        Props.Row("Turn", Theme.DialogLabelWidth);
        ImGui.SetNextItemWidth(Flow.Fit(Theme.ComboWidth));
        ImGui.Combo("##turn", ref choices.Turn, Turns, Turns.Length);
        Props.Row("Scale", Theme.DialogLabelWidth);
        ImGui.SetNextItemWidth(Flow.Fit(Theme.NumberWidth));
        ImGui.InputFloat("##scale", ref choices.Scale, 0f, 0f, "%.4g");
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
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Deletes the current objects first.");
        if (imported.Bones.Count > 0)
        {
            ImGui.SameLine();
            ImGui.Checkbox("Replace skeleton", ref choices.Replace);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Old animations won't match the new skeleton.");
        }

        bool bindable = imported.Bones.Count > 0 && model.Skeleton.Count > 0 && !choices.Replace;
        if (bindable)
        {
            ImGui.SameLine();
            ImGui.Checkbox("Bind to this model's skeleton", ref choices.Bind);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Weights by bone name.");
        }

        if (model.Shapes.Any(s => s.Levels is { Count: > 0 }))
        {
            ImGui.Checkbox("Make detail levels", ref choices.MakeLevels);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Generates LODs for new objects.");
        }

        if (choices.Replace) Note.Draw($"The model's {Words.Count(model.Shapes.Count, "object")} and {Words.Count(model.Skeleton.Count, "bone")} are replaced by the file's, with {Words.Count(imported.Bones.Count, "bone")}.", Theme.Warn);
        else if (choices.Skinned(model)) Unmatched(imported, model);
        else if (model.Skeleton.Count > 0)
        {
            Props.Row("Ride Bone", Theme.DialogLabelWidth);
            ImGui.SetNextItemWidth(Flow.Fit(Theme.ComboWidth));
            string[] bones = [.. model.Skeleton.Select(b => b.Name)];
            choices.RigidBone = Math.Clamp(choices.RigidBone, 0, bones.Length - 1);
            ImGui.Combo("##bone", ref choices.RigidBone, bones, bones.Length);
        }

        Note.Draw(string.Join(' ', imported.Notes));
    }

    private static void Unmatched(ImportedModel imported, ModelData model)
    {
        if (ModelImport.UnmatchedBones(model, imported) is not { Count: > 0 } missing) return;
        Note.Draw($"{Words.Count(missing.Count, "bone")} not in this model, so no weight: {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? ", ..." : "")}", Theme.Warn);
    }

    private void Footer(ModelImportChoices choices, ModelData model)
    {
        int picked = choices.Imported is null ? 0 : choices.Meshes.Length;
        bool rideable = model.Skeleton.Count > 0 || choices.Replace;
        bool same = picked > 0 && !choices.Changes(model);
        ImGui.BeginDisabled(picked == 0 || same || model.Materials.Count == 0 || !rideable);
        if (ImGui.Button($"Import {Words.Count(picked, "Object")}", Theme.DialogWideButton))
        {
            _window.Close();
            state.Edit(choices.Edit(model));
            state.ModelExchange.Pending = null;
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton))
        {
            _window.Close();
            state.ModelExchange.Pending = null;
        }

        string? why = model.Materials.Count == 0 ? "Add a material first." : !rideable ? "The model has no bones."
            : !same ? null : Enumerable.Range(0, choices.Include.Length).Any(choices.Relit) ? "Only normals differ. Tick meshes to take them." : "Nothing changed.";
        if (why is null) return;
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        GeneralPage.Dim(why);
    }
}
