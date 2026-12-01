using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The right column of the Add Material window: everything about the picked material, and the way to take it.</summary>
/// <remarks>
/// <see cref="MaterialPicture"/> sits over textures, vertex data (marked against the target objects) and options. The footer holds the name, <see cref="PlacementNotes"/> and the button, disabled when
/// Only compatible rules the objects out.
/// </remarks>
internal sealed class MaterialDetail(MaterialListing listing, MaterialDestination destination, MaterialPicture picture, Action<ModelDocument, MaterialCatalogue> place)
{
    private const float FooterGap = 8f, AddHeight = 28f;

    public void Draw(ModelDocument document, MaterialCatalogue catalogue)
    {
        // No footer with nothing picked.
        bool picked = listing.HasPick(catalogue);
        if (picked) destination.Suggest(document, catalogue.Entries[listing.Picked].Name);
        MaterialPlacement placement = destination.Placement(document);
        (string Text, Vector4 Color)[] notes = picked ? [.. PlacementNotes.For(destination.In(document), placement, catalogue.Kinds[catalogue.Entries[listing.Picked].Kind], catalogue.SamplersOf(catalogue.Entries[listing.Picked]))] : [];
        float room = ImGui.GetContentRegionAvail().X;
        float named = destination.Replacing < 0 ? ImGui.GetFrameHeight() + FooterGap : 0f;
        float footer = picked ? FooterGap + named + AddHeight + notes.Sum(n => ImGui.CalcTextSize(n.Text, false, room).Y + FooterGap) : 0f;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        ImGui.BeginChild("detailBody", new Vector2(0, -footer), ImGuiChildFlags.None, ImGuiWindowFlags.None);
        if (picked) Body(document, catalogue, placement);
        else Unpicked();
        ImGui.EndChild();
        ImGui.PopStyleColor();
        if (!picked) return;
        ImGui.Dummy(new Vector2(0, FooterGap));
        Footer(document, catalogue, placement, notes);
    }

    private static void Unpicked()
    {
        ImGui.Dummy(new Vector2(0, 60));
        float inside = ImGui.GetContentRegionAvail().X;
        MaterialList.Centered("Pick a material", Theme.TextBright, inside);
        ImGui.Dummy(new Vector2(0, 4));
        MaterialList.Centered("to see it, what it sets and what it needs,", Theme.TextDim, inside);
        MaterialList.Centered("and to add it.", Theme.TextDim, inside);
    }

    private void Body(ModelDocument document, MaterialCatalogue catalogue, MaterialPlacement placement)
    {
        MaterialEntry entry = catalogue.Entries[listing.Picked];
        MaterialKind kind = catalogue.Kinds[entry.Kind];
        float width = ImGui.GetContentRegionAvail().X - 24f;
        ImGui.Dummy(new Vector2(0, 10));
        Indented(() => picture.Draw(document, placement, catalogue, entry, width));
        ImGui.Dummy(new Vector2(0, 8));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextUnformatted(entry.Name);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            GeneralPage.Dim($"from {catalogue.ModelOf(entry)}, like {kind.Uses:N0} {(kind.Uses == 1 ? "material" : "materials")} in the game");
        });

        Traits(catalogue.SamplersOf(entry), kind, placement.Attributes, width);
        ImGui.Dummy(new Vector2(0, 8));
    }

    private static void Traits(IReadOnlyList<string> samplers, MaterialKind kind, IReadOnlyList<string>? have, float width)
    {
        if (samplers.Count > 0) Group($"Textures  {samplers.Count}", () => { foreach (string sampler in samplers) Row(sampler, SamplerHints.Find(sampler)?.Title, width); }, width);
        if (kind.Attributes.Count > 0)
            Group($"Vertex data  {kind.Attributes.Count}", () =>
            {
                foreach (string attribute in kind.Attributes)
                {
                    bool there = have is null || have.Contains(attribute) || VertexAttributes.IsSkin(attribute);
                    bool made = !there && VertexAttributes.CanMake(attribute);
                    Row(attribute, have is null ? null : there ? "in the object" : made ? "will be added" : "missing", width, have is null ? null : there ? Theme.Good : made ? null : Theme.Bad);
                }
            }, width);
        // Options come last, as there can be hundreds.
        if (kind.Options.Count > 0) Group($"Options  {kind.Options.Count}", () => { foreach (var option in kind.Options.OrderBy(o => o.Key, StringComparer.Ordinal)) Row(option.Key, option.Value, width); }, width);
    }

    private void Footer(ModelDocument document, MaterialCatalogue catalogue, MaterialPlacement placement, (string Text, Vector4 Color)[] notes)
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (destination.Replacing < 0)
        {
            ImGui.SetNextItemWidth(width);
            ImGui.InputTextWithHint("##name", "Name in this model", ref destination.Name, 96);
            ImGui.Dummy(new Vector2(0, FooterGap));
        }

        foreach ((string text, Vector4 color) in notes)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.PushTextWrapPos(0f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0, FooterGap));
        }

        bool unsuited = listing.OnlyCompatible && !placement.Suits(catalogue.Kinds[catalogue.Entries[listing.Picked].Kind]);
        ImGui.BeginDisabled(unsuited || (!placement.Replaces && destination.Name.Trim().Length == 0));
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.AccentHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.AccentActive);
        if (ImGui.Button(placement.Replaces ? "Replace Material" : "Add Material", new Vector2(width - 84f, AddHeight))) place(document, catalogue);
        ImGui.PopStyleColor(3);
        ImGui.EndDisabled();
        if (unsuited && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Turn off Only compatible to use it anyway.");
        ImGui.SameLine();
        if (ImGui.Button("Close", new Vector2(76f, AddHeight))) ImGui.CloseCurrentPopup();
    }

    private static void Indented(Action draw)
    {
        ImGui.Indent(12f);
        draw();
        ImGui.Unindent(12f);
    }

    private static void Group(string title, Action content, float width)
    {
        ImGui.Dummy(new Vector2(0, 12));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(title.ToLowerInvariant());
            ImGui.PopStyleColor();
            Vector2 at = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(at + new Vector2(0, 1), at + new Vector2(width, 1), ImGui.GetColorU32(Theme.Separator));
            ImGui.Dummy(new Vector2(0, 5));
            content();
        });
    }

    private static void Row(string label, string? value, float width, Vector4? valueColor = null)
    {
        float valueWidth = value is null ? 0f : Math.Min(ImGui.CalcTextSize(value).X, width * 0.4f);
        ImGui.TextUnformatted(Props.Elide(label, width - valueWidth - 12f));
        if (ImGui.IsItemHovered() && ImGui.CalcTextSize(label).X > width - valueWidth - 12f) ImGui.SetTooltip(label);
        if (value is null) return;
        ImGui.SameLine(width - valueWidth);
        ImGui.PushStyleColor(ImGuiCol.Text, valueColor ?? Theme.TextDim);
        ImGui.TextUnformatted(Props.Elide(value, valueWidth));
        ImGui.PopStyleColor();
    }
}
