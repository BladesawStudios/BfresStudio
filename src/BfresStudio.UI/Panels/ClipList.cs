using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The clips found for a model, grouped under their files, in a scrolling list.</summary>
/// <remarks>
/// A file the user opened or one named for the model starts open, as every file does while there is a search, and clicking a file's row opens or shuts it. Only the rows in sight are drawn, since a game has tens of thousands
/// of clips. The clips are found again when the model, the search or the files listed change.
/// </remarks>
internal sealed class ClipList(StudioState state)
{
    private readonly HashSet<string> _toggled = new(StringComparer.OrdinalIgnoreCase);
    private (ModelDocument Document, int Version, string Search, bool OnlyFitting)? _foundFor;
    private IReadOnlyList<FoundAnimations> _found = [];
    // A file's own row has no clip, which is -1.
    private readonly List<(FoundAnimations File, int Clip)> _rows = [];

    public void Draw(ModelDocument document, string search, bool onlyFitting, Vector2 size)
    {
        var wanted = (document, state.Animations.Version, search, onlyFitting);
        if (_foundFor != wanted)
        {
            _foundFor = wanted;
            _found = AnimationSearch.Find(state.Animations.Listed(document), document, search, onlyFitting, state.Animations.Opened);
            Rows(search);
        }

        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        ImGui.BeginChild("clips", size);
        if (_rows.Count == 0) GeneralPage.Dim(search.Length > 0 ? "No clip matches the search." : onlyFitting ? "No clip listed fits this model's skeleton." : "No clips are listed.");
        float row = Theme.RowHeight, width = ImGui.GetContentRegionAvail().X;
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / row)), last = Math.Min(_rows.Count, first + (int)(size.Y / row) + 2);
        bool changed = false;
        for (int i = first; i < last; i++)
        {
            ImGui.SetCursorPos(new Vector2(0, i * row));
            ImGui.PushID(i);
            var (file, clip) = _rows[i];
            if (clip < 0) changed |= FileRow(file, search, new Vector2(width, row));
            else ClipRow(file, clip, new Vector2(width, row));
            ImGui.PopID();
        }

        ImGui.SetCursorPos(new Vector2(0, _rows.Count * row));
        ImGui.Dummy(Vector2.Zero);
        ImGui.EndChild();
        ImGui.PopStyleColor();
        if (changed) Rows(search);
    }

    private static bool Open(FoundAnimations file, string search, bool toggled) => (file.Kin > 0 || search.Length > 0) != toggled;

    private void Rows(string search)
    {
        _rows.Clear();
        foreach (FoundAnimations file in _found)
        {
            _rows.Add((file, -1));
            if (!Open(file, search, _toggled.Contains(file.Entry.Path))) continue;
            for (int c = 0; c < file.Clips.Count; c++) _rows.Add((file, c));
        }
    }

    private bool FileRow(FoundAnimations file, string search, Vector2 size)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.InvisibleButton("##file", size);
        if (clicked && !_toggled.Remove(file.Entry.Path)) _toggled.Add(file.Entry.Path);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        if (ImGui.IsItemHovered()) draw.AddRectFilled(min, min + size, ImGui.GetColorU32(Theme.FieldHover), Theme.ListRounding);
        if (ImGui.IsItemHovered()) Tooltip.Show(file.Entry.Path);
        Icons.Disclosure(draw, min + new Vector2(11f, size.Y / 2f), Open(file, search, _toggled.Contains(file.Entry.Path)), ImGui.GetColorU32(Theme.TextDim));
        Row(draw, min, size, 22f, (Path.GetFileName(file.Entry.Path), Theme.TextBright), (file.Clips.Count.ToString(), Theme.TextDim));
        return clicked;
    }

    private void ClipRow(FoundAnimations file, int index, Vector2 size)
    {
        ClipEntry clip = file.Clips[index];
        ClipReference reference = new(file.Entry.Path, clip.Name);
        Vector2 min = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton("##clip", size)) state.Animations.RequestClip(reference);
        bool chosen = state.Animations.Chosen == reference, hot = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        if (chosen || hot) draw.AddRectFilled(min, min + size, ImGui.GetColorU32(chosen ? Theme.Accent : Theme.FieldHover), Theme.ListRounding);
        if (hot) Tooltip.Show($"{clip.Name}\n{clip.Frames} frames{(clip.Loop ? ", looping" : "")}\n{file.Fits[index]:P0} of the {file.Entry.Rigs[clip.Rig].Count} bones it moves are in this model");
        Vector4 name = chosen ? Theme.TextBright : file.Fits[index] >= SkeletonMatch.Enough ? Theme.Text : Theme.TextDim;
        Row(draw, min, size, 34f, (clip.Name, name), (clip.Frames.ToString(), chosen ? Theme.TextBright : Theme.TextDim));
    }

    // A name from the left and a count against the right edge.
    private static void Row(ImDrawListPtr draw, Vector2 min, Vector2 size, float indent, (string Text, Vector4 Color) name, (string Text, Vector4 Color) count)
    {
        float y = min.Y + (size.Y - ImGui.GetFontSize()) / 2f, counted = ImGui.CalcTextSize(count.Text).X;
        draw.AddText(new Vector2(min.X + indent, y), ImGui.GetColorU32(name.Color), Props.Elide(name.Text, size.X - indent - counted - 16f));
        draw.AddText(new Vector2(min.X + size.X - counted - 8f, y), ImGui.GetColorU32(count.Color), count.Text);
    }
}
