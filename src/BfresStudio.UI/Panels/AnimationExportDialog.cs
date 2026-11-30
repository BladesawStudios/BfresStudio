using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the user picks the clips that go with the model into a glTF file.</summary>
/// <remarks>It lists the clips the game loads for the model, with those of the open file and of files the user opened. The clips that are playing start ticked.</remarks>
public sealed class AnimationExportDialog(StudioState state)
{
    private const string Title = "Export glTF";
    private readonly HashSet<ClipReference> _chosen = [];
    private IReadOnlyList<ClipReference> _listed = [];
    private IReadOnlyDictionary<string, string> _labels = new Dictionary<string, string>();
    private (ModelDocument Document, int Version)? _listedFor;
    private string _search = "";
    private bool _opened, _textures = true;

    public void Draw(Vector2 window)
    {
        AnimationExchange exchange = state.Animations.Exchange;
        if (!exchange.ExportOpen || state.Document is not { Models.Count: > 0 } document)
        {
            (_opened, exchange.ExportOpen) = (false, false);
            return;
        }

        if (!_opened)
        {
            _search = "";
            _chosen.Clear();
            _chosen.UnionWith(state.Animations.Playback.Layers.Select(l => l.From).OfType<ClipReference>());
        }

        if (!Modal.Begin(Title, ref _opened, window, Theme.ExportDialog))
        {
            exchange.ExportOpen = false;
            return;
        }

        List(document);
        ImGui.TextWrapped("Writes the model and the ticked animations as one GLB file. Blender opens it as it is: set the scene to 30 frames a second first.");
        ImGui.SetNextItemWidth(-1f);
        ImGui.InputTextWithHint("##search", "Search clips and files", ref _search, 96);
        ClipReference[] shown = [.. _listed.Where(c => c.Clip.Contains(_search, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(c.File).Contains(_search, StringComparison.OrdinalIgnoreCase))];
        if (ImGui.Button("Tick All")) _chosen.UnionWith(shown);
        ImGui.SameLine();
        if (ImGui.Button("Untick All")) _chosen.ExceptWith(shown);
        Rows(shown);
        ImGui.Checkbox("With pictures of the colour textures", ref _textures);
        Footer(exchange);
        Modal.End();
    }

    private void List(ModelDocument document)
    {
        if (_listedFor is { } was && ReferenceEquals(was.Document, document) && was.Version == state.Animations.Version) return;
        _listedFor = (document, state.Animations.Version);
        GameAnimations game = GameAnimations.For(state.Animations.Actors, document);
        IReadOnlyList<FoundAnimations> found = AnimationSearch.Find(state.Animations.Listed(document), document, "", ClipScope.Used, game, state.Animations.Opened);
        _listed = [.. found.SelectMany(f => f.Clips.Select(c => new ClipReference(f.Entry.Path, c.Name, c.Kind)))];
        _labels = FileLabels.For(found.Select(f => f.Entry.Path));
    }

    private void Rows(ClipReference[] shown)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        float height = MathF.Max(Theme.RowHeight * 4f, ImGui.GetContentRegionAvail().Y - Theme.DialogFooter);
        ImGui.BeginChild("clips", new Vector2(0, height));
        if (shown.Length == 0) GeneralPage.Dim(_listed.Count == 0 ? "No clips are listed for this model." : "No clip matches the search.");
        float width = ImGui.GetContentRegionAvail().X;
        VirtualRows.Draw(shown.Length, ImGui.GetFrameHeightWithSpacing(), height, i =>
        {
            ClipReference clip = shown[i];
            bool ticked = _chosen.Contains(clip);
            if (ImGui.Checkbox(Props.Elide(clip.Clip, width * 0.5f), ref ticked) && !_chosen.Remove(clip)) _chosen.Add(clip);
            ImGui.SameLine(width * 0.58f);
            GeneralPage.Dim(Props.Elide($"{clip.Kind.Label()}  ·  {_labels[clip.File]}", width * 0.4f));
        });
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    private void Footer(AnimationExchange exchange)
    {
        ClipReference[] picked = [.. _listed.Where(_chosen.Contains)];
        string label = picked.Length == 0 ? "Export Model..." : $"Export {picked.Length} Animation{(picked.Length == 1 ? "" : "s")}...";
        if (ImGui.Button(label, Theme.DialogWideButton))
        {
            ImGui.CloseCurrentPopup();
            exchange.RequestExport(picked, _textures);
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            ImGui.CloseCurrentPopup();
            exchange.ExportOpen = false;
        }
    }
}
