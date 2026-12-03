using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The settings of the import window: how the picked file is read, and what the import does to the model.</summary>
/// <remarks>
/// A panel for the file, with the model it is for and what was read from it, and one for the import of a file that reads, with its warnings. The file is read again whenever a setting that changes how it is read
/// changes.
/// </remarks>
internal static class ModelImportSettings
{
    public static void Draw(ModelDocument document, ModelImportChoices choices)
    {
        choices.Read(document);
        Source(document, choices);
        if (choices.Imported is { } imported) Import(choices, imported, document.Models[choices.Model]);
    }

    private static void Source(ModelDocument document, ModelImportChoices choices)
    {
        using Section section = Section.Begin("File");
        if (!section.Open) return;
        FilePath.Draw(choices.Source.Path);
        if (choices.Targets is null) ModelCombo.Row(document, ref choices.Model, Theme.ImportLabelWidth);
        Turn("Turn X", ref choices.Turn.X);
        Turn("Turn Y", ref choices.Turn.Y);
        Turn("Turn Z", ref choices.Turn.Z);
        Row("Scale", Theme.NumberWidth);
        ImGui.InputFloat("##scale", ref choices.Scale, 0f, 0f, "%.4g");
        if (choices.Scale <= 0f) choices.Scale = 1f;
        // Apply this frame's changes before reporting.
        choices.Read(document);
        if (choices.Imported is { } imported) Note.Draw(string.Join(' ', imported.Notes));
    }

    private static void Import(ModelImportChoices choices, ImportedModel imported, ModelData model)
    {
        using Section section = Section.Begin("Import");
        if (!section.Open) return;
        if (choices.Targets is { } targets) Targeted(choices, targets, model);
        else
        {
            ImGui.BeginDisabled(choices.Replace);
            bool removing = choices.Replace || choices.RemoveObjects;
            if (ImGui.Checkbox("Replace objects", ref removing)) choices.RemoveObjects = removing;
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Tooltip.Show("Deletes the current objects first.");
        }

        if (imported.Bones.Count > 0 && choices.Targets is null)
        {
            ImGui.Checkbox("Replace skeleton", ref choices.Replace);
            if (ImGui.IsItemHovered()) Tooltip.Show("Old animations won't match the new skeleton.");
        }

        if (imported.Bones.Count > 0 && model.Skeleton.Count > 0 && !choices.Replace)
        {
            ImGui.Checkbox("Bind to this model's skeleton", ref choices.Bind);
            if (ImGui.IsItemHovered()) Tooltip.Show("Weights by bone name.");
        }

        DetailLevelRow(choices, model);

        if (choices.Replace) Note.Draw($"The model's {Words.Count(model.Shapes.Count, "object")} and {Words.Count(model.Skeleton.Count, "bone")} are replaced by the file's, with {Words.Count(imported.Bones.Count, "bone")}.", Theme.Warn);
        else if (choices.Skinned(model)) Unmatched(imported, model);
        else if (model.Skeleton.Count > 0) RideBone(choices, model);
    }

    // Says which objects the meshes take the place of, and when there are not as many meshes as objects.
    private static void Targeted(ModelImportChoices choices, ObjectTargets targets, ModelData model)
    {
        string[] names = [.. targets.Shapes.Order().Where(s => (uint)s < (uint)model.Shapes.Count).Select(s => model.Shapes[s].Name)];
        Note.Draw($"Replaces {(names.Length == 1 ? names[0] : $"{names.Length} objects: {string.Join(", ", names.Take(4))}{(names.Length > 4 ? ", ..." : "")}")} with the ticked meshes, in order, each taking over an object's name, bone and material.");
        int meshes = choices.Meshes.Length;
        if (meshes < names.Length) Note.Draw($"Only {Words.Count(meshes, "mesh", "meshes")} for {Words.Count(names.Length, "object")}: the rest are deleted.", Theme.Warn);
    }

    // Which detail levels the new objects get: the file's own, or a number of them to make no matter what the file has.
    private static void DetailLevelRow(ModelImportChoices choices, ModelData model)
    {
        int usual = DetailLevels.Usual(model).Count;
        string[] names = ["Same as the file (" + usual + ")", .. Enumerable.Range(0, DetailLevels.MostLevels + 1).Select(n => n == 0 ? "None" : n.ToString())];
        int chosen = choices.LevelCount + 1;
        Row("Detail Levels", Theme.ComboWidth);
        if (ImGui.Combo("##levels", ref chosen, names, names.Length)) choices.LevelCount = chosen - 1;
        if (ImGui.IsItemHovered()) Tooltip.Show("How many lower detail levels each new object gets. The file's own count is right unless another tool left it with too few; then pick the number here.");
    }

    private static void Turn(string label, ref float degrees)
    {
        Row(label, Theme.NumberWidth);
        if (ImGui.InputFloat("##" + label, ref degrees, ModelImportOptions.TurnStep, ModelImportOptions.TurnStep, "%.0f°")) degrees = ModelImportOptions.Stepped(degrees);
    }

    private static void RideBone(ModelImportChoices choices, ModelData model)
    {
        Row("Ride Bone", Theme.ComboWidth);
        string[] bones = [.. model.Skeleton.Select(b => b.Name)];
        choices.RigidBone = Math.Clamp(choices.RigidBone, 0, bones.Length - 1);
        ImGui.Combo("##bone", ref choices.RigidBone, bones, bones.Length);
    }

    private static void Unmatched(ImportedModel imported, ModelData model)
    {
        if (ModelImport.UnmatchedBones(model, imported) is not { Count: > 0 } missing) return;
        Note.Draw($"{Words.Count(missing.Count, "bone")} not in this model, so no weight: {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? ", ..." : "")}", Theme.Warn);
    }

    private static void Row(string label, float width)
    {
        Props.Row(label, Theme.ImportLabelWidth);
        ImGui.SetNextItemWidth(MathF.Min(width, ImGui.GetContentRegionAvail().X - Props.RightInset));
    }
}
