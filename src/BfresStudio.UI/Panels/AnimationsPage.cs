using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Animations tab: the clips that are playing, and every clip there is for the model, to search and click.</summary>
/// <remarks>
/// The list holds what the game loads for the model, which the actors that show it name; it can be widened to whatever fits the model's bones and materials or to every clip, and narrowed to one kind.
/// Clicking a clip plays it. A file can be opened to list its clips beside the game's, and animations go to and from other tools as glTF. What is playing is a <see cref="PlayingList"/> and the list itself a <see cref="ClipList"/>.
/// </remarks>
public sealed class AnimationsPage(StudioState state)
{
    private const float ShortestList = 220f;
    private static readonly ClipKind[] Kinds = Enum.GetValues<ClipKind>();
    private static readonly string[] KindChoices = ["All kinds", .. Kinds.Select(k => k.Label())];

    private static readonly string[] ScopeChoices = ["Loaded by the game", "Fits this model", "Everything"];

    private readonly PlayingList _playing = new(state);
    private readonly ClipList _list = new(state);
    private string _search = "";
    private ClipScope _scope = ClipScope.Used;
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
        Scope();
        if (ImGui.Button("Open File...")) state.Animations.RequestOpenFile();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Or drop the file on the window.");
        Exchanging(document);
        if (state.Animations.Status is { } status) Note.Draw(status);
        else if (_scope == ClipScope.Used) Shown();
        float height = MathF.Max(ShortestList, ImGui.GetContentRegionAvail().Y - 14f);
        _list.Draw(document, _search.Trim(), _scope, _kind == 0 ? null : Kinds[_kind - 1], new Vector2(ImGui.GetContentRegionAvail().X - 8f, height));
    }

    private void Exchanging(ModelDocument document)
    {
        if (document.Models.Count == 0) return;
        if (ImGui.Button("Import glTF...")) state.Animations.Exchange.RequestImport();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Or drop a GLB or glTF on the window.");
        ImGui.SameLine();
        if (ImGui.Button("Export glTF...")) state.ModelExchange.OpenExport(animations: true);
    }

    private void Scope()
    {
        int scope = (int)_scope;
        ImGui.SetNextItemWidth(-8f);
        if (ImGui.Combo("##scope", ref scope, ScopeChoices, ScopeChoices.Length)) _scope = (ClipScope)scope;
        if (!ImGui.IsItemHovered()) return;
        ImGui.SetTooltip($"Loaded by the game: what the model's actors use.\nFits this model: also clips with {SkeletonMatch.Enough:P0} of their bones or materials in it.");
    }

    // Says whose files the list holds: the actors that show the model.
    private void Shown()
    {
        if (_list.Game is not { } game) return;
        int others = game.Actors.Count - 1;
        Note.Draw(others < 0 ? "No actor uses this model: files matched by name." : $"Shown by {game.Actors[0]}{(others > 0 ? $" and {others} more" : "")}");
        if (others > 0 && ImGui.IsItemHovered()) ImGui.SetTooltip(string.Join('\n', game.Actors.Take(30)) + (others >= 30 ? "\n..." : ""));
    }

    private void Playing(ModelDocument document)
    {
        if (state.Animations.Playback.Layers.Count == 0) return;
        using Section section = Section.Begin("Playing");
        if (!section.Open) return;
        _playing.Draw(document);
        if (state.Animations.Playback.Layers.Count > 0 && ImGui.Button("Stop All")) state.Animations.Close();
    }
}
