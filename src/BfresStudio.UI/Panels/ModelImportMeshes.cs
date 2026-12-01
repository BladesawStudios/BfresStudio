using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The meshes of a file being imported, one to a row under headings: whether it comes, its colour, name and size, the material it gets and anything to say of it.</summary>
/// <remarks>
/// A mesh's colour is that of its material, as the pictures of the import window draw it. A mesh that draws an object no differently is marked as unchanged, since the object stays as the file has it. One that
/// differs only in its normals stays too, with a box that brings its normals in.
/// </remarks>
internal static class ModelImportMeshes
{
    // Where each column starts, from the left of a row.
    private readonly record struct Columns(float Name, float Triangles, float Material, float Status, float Width)
    {
        public static Columns Across(float width)
        {
            float name = ImGui.GetFrameHeight() + Theme.Swatch + ImGui.GetStyle().ItemSpacing.X * 2f;
            float status = width - Math.Clamp(width * 0.24f, Theme.MeshStatusLeast, Theme.MeshStatusWidth);
            float material = status - Theme.MeshColumnGap - Math.Clamp(width * 0.28f, Theme.MeshMaterialLeast, Theme.MeshMaterialWidth);
            return new Columns(name, material - Theme.MeshColumnGap - Theme.MeshTrianglesWidth, material, status, width);
        }
    }

    // The height the list asks for out of the room there is: its headings and rows, but no more rows than fill a share of the room and no fewer than two.
    public static float Height(int meshes, float room)
    {
        float row = ImGui.GetFrameHeightWithSpacing(), headings = ImGui.GetTextLineHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y * 2f;
        return headings + MathF.Max(2f * row, MathF.Min(meshes * row, room * 0.35f));
    }

    // Fills the room there is left.
    public static void Draw(ModelData model, ModelImportChoices choices)
    {
        ImportedModel imported = choices.Imported!;
        bool skinned = choices.Skinned(model);
        Columns columns = Columns.Across(ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ScrollbarSize);
        Headings(columns);
        ImGui.BeginChild("meshes");
        string[] materials = [.. model.Materials.Select(m => m.Name)];
        for (int i = 0; i < imported.Meshes.Count; i++)
        {
            ImGui.PushID(i);
            Row(columns, imported.Meshes[i], choices, i, materials);
            Status(columns, model, imported.Meshes[i], choices, i, skinned);
            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    private static void Headings(Columns columns)
    {
        float left = ImGui.GetCursorPosX();
        GeneralPage.Dim("Mesh");
        At(left + columns.Triangles + Theme.MeshTrianglesWidth - ImGui.CalcTextSize("Triangles").X);
        GeneralPage.Dim("Triangles");
        At(left + columns.Material);
        GeneralPage.Dim("Material");
        ImGui.Separator();
    }

    private static void Row(Columns columns, ImportedMesh mesh, ModelImportChoices choices, int i, string[] materials)
    {
        float left = ImGui.GetCursorPosX();
        ImGui.Checkbox("##in", ref choices.Include[i]);
        ImGui.SameLine();
        Vector2 at = ImGui.GetCursorScreenPos(), swatch = new(Theme.Swatch);
        float inset = (ImGui.GetFrameHeight() - Theme.Swatch) / 2f;
        ImGui.GetWindowDrawList().AddRectFilled(at + new Vector2(0, inset), at + new Vector2(0, inset) + swatch, ImGui.GetColorU32(new Vector4(Theme.Distinct(choices.Material[i]), 1f)), Theme.ListRounding);
        ImGui.Dummy(swatch);
        At(left + columns.Name);
        ImGui.AlignTextToFramePadding();
        Fitted(mesh.Name, columns.Triangles - columns.Name - Theme.MeshColumnGap);
        string triangles = $"{mesh.Indices.Length / 3:N0}";
        At(left + columns.Triangles + Theme.MeshTrianglesWidth - ImGui.CalcTextSize(triangles).X);
        ImGui.TextUnformatted(triangles);
        At(left + columns.Material);
        ImGui.SetNextItemWidth(columns.Status - columns.Material - Theme.MeshColumnGap);
        ImGui.Combo("##material", ref choices.Material[i], materials, materials.Length);
    }

    // What is to be said of a mesh, at the end of its row.
    private static void Status(Columns columns, ModelData model, ImportedMesh mesh, ModelImportChoices choices, int i, bool skinned)
    {
        float left = ImGui.GetCursorPosX();
        if (choices.Relit(i))
        {
            At(left + columns.Status);
            ImGui.Checkbox("Take its normals", ref choices.Relight[i]);
            if (ImGui.IsItemHovered()) Tooltip.Show("Only normals differ. Remakes the object.");
        }
        else if (choices.Keeps(i))
        {
            At(left + columns.Status);
            GeneralPage.Dim("unchanged");
        }
        else if (ModelImport.Problem(mesh, skinned, model) is { } problem)
        {
            At(left + columns.Status);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Warn);
            Fitted(problem, columns.Width - columns.Status);
            ImGui.PopStyleColor();
        }
    }

    // Goes on along the line just drawn, from this far across.
    private static void At(float x)
    {
        ImGui.SameLine();
        ImGui.SetCursorPosX(x);
    }

    // Text cut to the room it has, whole in a tooltip when it was cut.
    private static void Fitted(string text, float room)
    {
        string shown = Props.Elide(text, room);
        ImGui.TextUnformatted(shown);
        if (shown != text && ImGui.IsItemHovered()) Tooltip.Show(text);
    }
}
