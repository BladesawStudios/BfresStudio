using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The playing clips, one row each from the first started to the last, with a button on each that takes it away.</summary>
/// <remarks>A row's tooltip says where the clip came from, how long it is and how much of what it moves the model has. A clip with curves the studio cannot read is marked.</remarks>
internal sealed class PlayingList(StudioState state)
{
    public void Draw(ModelDocument document)
    {
        PlayingClip? taken = null;
        float row = Theme.RowHeight, width = ImGui.GetContentRegionAvail().X - 8f;
        for (int i = 0; i < state.Animations.Playback.Layers.Count; i++)
        {
            PlayingClip layer = state.Animations.Playback.Layers[i];
            ImGui.PushID(i);
            if (Row(document, layer, new Vector2(width, row))) taken = layer;
            ImGui.PopID();
        }

        if (taken is not null) state.Animations.Remove(taken);
        int unread = state.Animations.Playback.Layers.Sum(l => l.Clip.Unread);
        if (unread > 0) ImGui.TextColored(Theme.Bad, $"{unread} curves are stored in a way the studio cannot read.");
    }

    // True when the row's button was clicked.
    private static bool Row(ModelDocument document, PlayingClip layer, Vector2 size)
    {
        AnimationClip clip = layer.Clip;
        Vector2 min = ImGui.GetCursorScreenPos(), button = new(size.Y, size.Y);
        ImGui.InvisibleButton("##layer", new Vector2(size.X - button.X, size.Y));
        if (ImGui.IsItemHovered()) Tooltip.Show(About(document, layer));
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, min + size, ImGui.GetColorU32(Theme.Field), Theme.ListRounding);
        string kind = clip.Kind.Label();
        float y = min.Y + (size.Y - ImGui.GetFontSize()) / 2f, labelled = ImGui.CalcTextSize(kind).X;
        draw.AddText(new Vector2(min.X + 8f, y), ImGui.GetColorU32(Theme.Text), Props.Elide(clip.Name, size.X - button.X - labelled - 24f));
        draw.AddText(new Vector2(min.X + size.X - button.X - labelled - 4f, y), ImGui.GetColorU32(clip.Unread > 0 ? Theme.Bad : Theme.TextDim), kind);
        ImGui.SetCursorScreenPos(new Vector2(min.X + size.X - button.X, min.Y));
        bool clicked = ImGui.InvisibleButton("##remove", button), hot = ImGui.IsItemHovered();
        if (hot) Tooltip.Show("Stop this clip");
        Icons.Cross(draw, new Vector2(min.X + size.X - button.X / 2f, min.Y + size.Y / 2f), ImGui.GetColorU32(hot ? Theme.TextBright : Theme.TextDim));
        return clicked;
    }

    private static string About(ModelDocument document, PlayingClip layer)
    {
        AnimationClip clip = layer.Clip;
        string[] targets = [.. clip.Targets.Distinct()];
        HashSet<string> own = [.. clip.Kind.MovesMaterials() ? document.Models.SelectMany(m => m.Materials).Select(m => m.Name) : document.Models.SelectMany(m => m.Skeleton).Select(b => b.Name)];
        string from = layer.From is { } reference ? $"\n{Path.GetFileName(reference.File)}" : "";
        return $"{clip.Name}{from}\n{clip.FrameCount} frames{(clip.Loop ? ", looping" : "")}\n{targets.Count(own.Contains)} of the {targets.Length} {clip.Kind.Targets()} it moves are in this model";
    }
}
