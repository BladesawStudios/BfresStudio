using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Animations tab: the clips that are playing, and every clip there is for the model, to search and click.</summary>
/// <remarks>
/// Clips are matched to the model by the names of the bones or materials they move, so the list holds what fits it unless the box that says so is cleared, and it can be narrowed to one kind. Clicking a
/// clip plays it. A file can be opened to list its clips beside the game's. What is playing is a <see cref="PlayingList"/> and the list itself a <see cref="ClipList"/>.
/// </remarks>
public sealed class AnimationsPage(StudioState state)
{
    private const float ShortestList = 220f;
    private static readonly ClipKind[] Kinds = Enum.GetValues<ClipKind>();
    private static readonly string[] KindChoices = ["All kinds", .. Kinds.Select(k => k.Label())];

    private readonly PlayingList _playing = new(state);
    private readonly ClipList _list = new(state);
    private string _search = "";
    private bool _onlyFitting = true;
    // 0 for every kind, else one more than the kind's place among them.
    private int _kind;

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
        ImGui.SetNextItemWidth(-8f);
        ImGui.Combo("##kind", ref _kind, KindChoices, KindChoices.Length);
        ImGui.Checkbox("Fits this model", ref _onlyFitting);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"List only the clips whose bones or materials this model has (at least {SkeletonMatch.Enough:P0} of those a clip moves).");
        Flow.Next(Flow.ButtonWidth("Open File..."));
        if (ImGui.Button("Open File...")) state.Animations.RequestOpenFile();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("List the animations of a file of your own. A file can also be dropped on the window.");
        if (state.Animations.Status is { } status) GeneralPage.Dim(status);
        float height = MathF.Max(ShortestList, ImGui.GetContentRegionAvail().Y - 14f);
        _list.Draw(document, _search.Trim(), _onlyFitting, _kind == 0 ? null : Kinds[_kind - 1], new Vector2(ImGui.GetContentRegionAvail().X - 8f, height));
    }

    private void Playing(ModelDocument document)
    {
        if (state.Animations.Playback.Layers.Count == 0) return;
        using Section section = Section.Begin("Playing");
        if (!section.Open) return;
        _playing.Draw(document);
        if (state.Viewport.Mode == RenderMode.Shaded) GeneralPage.Dim("The Decompiled view does not play animations.");
        if (state.Animations.Playback.Layers.Count > 0 && ImGui.Button("Stop All")) state.Animations.Close();
    }
}
