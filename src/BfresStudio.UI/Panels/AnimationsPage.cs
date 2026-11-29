using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Animations tab: the clip that is playing, and every clip there is for the model, to search and click.</summary>
/// <remarks>
/// Clips are matched to the model by the bones they move, so the list holds what fits it unless the box that says so is cleared. Clicking a clip plays it. A file can be opened to list its clips beside the
/// game's. The list itself is a <see cref="ClipList"/>.
/// </remarks>
public sealed class AnimationsPage(StudioState state)
{
    private const float ShortestList = 220f;

    private readonly ClipList _list = new(state);
    private string _search = "";
    private bool _onlyFitting = true;

    public void Draw()
    {
        if (state.Document is not { } document)
        {
            GeneralPage.Dim("Nothing is open.");
            return;
        }

        Playing(document);
        using Section section = Section.Begin("Clips");
        if (!section.Open) return;
        ImGui.SetNextItemWidth(-8f);
        ImGui.InputTextWithHint("##search", "Search clips and files", ref _search, 96);
        ImGui.Checkbox("Fits this model", ref _onlyFitting);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"List only the clips whose bones this model has (at least {SkeletonMatch.Enough:P0} of those a clip moves).");
        Flow.Next(Flow.ButtonWidth("Open File..."));
        if (ImGui.Button("Open File...")) state.Animations.RequestOpenFile();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("List the animations of a file of your own. A file can also be dropped on the window.");
        if (state.Animations.Status is { } status) GeneralPage.Dim(status);
        float height = MathF.Max(ShortestList, ImGui.GetContentRegionAvail().Y - 14f);
        _list.Draw(document, _search.Trim(), _onlyFitting, new Vector2(ImGui.GetContentRegionAvail().X - 8f, height));
    }

    private void Playing(ModelDocument document)
    {
        if (state.Animations.Playback.Clip is not { } clip) return;
        using Section section = Section.Begin("Playing");
        if (!section.Open) return;
        Props.Clipped("Clip", clip.Name);
        if (state.Animations.Chosen is { } chosen) Props.Clipped("File", Path.GetFileName(chosen.File));
        Props.Value("Length", $"{clip.FrameCount} frames{(clip.Loop ? ", looping" : "")}");
        if (clip is SkeletalClip skeletal)
        {
            string[] bones = [.. skeletal.Tracks.Select(t => t.Bone)];
            int shared = document.Models.Count == 0 ? 0 : document.Models.Max(m => SkeletonMatch.Shared(bones, m));
            Props.Value("Bones", $"{shared} of {bones.Length} are in this model");
        }

        if (clip.Unread > 0) ImGui.TextColored(Theme.Bad, $"{clip.Unread} curves are stored in a way the studio cannot read.");
        if (state.Viewport.Mode == RenderMode.Shaded) GeneralPage.Dim("The Decompiled view shows the bind pose.");
        if (ImGui.Button("Back to Bind Pose")) state.Animations.Close();
    }
}
