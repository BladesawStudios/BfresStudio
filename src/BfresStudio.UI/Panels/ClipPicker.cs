using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A searchable list of the clips that can go with a model into a file, each with a tick.</summary>
/// <remarks>It lists the clips the game loads for the model, with those of the open file and of files the user opened. After <see cref="Reset"/> the clips that are playing are ticked.</remarks>
internal sealed class ClipPicker(StudioState state)
{
    private readonly HashSet<ClipReference> _chosen = [];
    private IReadOnlyList<ClipReference> _listed = [];
    private IReadOnlyDictionary<string, string> _labels = new Dictionary<string, string>();
    private (ModelDocument Document, int Version)? _listedFor;
    private string _search = "";

    // The ticked clips, in the order they are listed.
    public ClipReference[] Picked => [.. _listed.Where(_chosen.Contains)];

    public void Reset()
    {
        _search = "";
        _chosen.Clear();
        _chosen.UnionWith(state.Animations.Playback.Layers.Select(l => l.From).OfType<ClipReference>());
    }

    // Whether the model has any clip to list.
    public bool Any(ModelDocument document)
    {
        if (_listedFor is { } was && ReferenceEquals(was.Document, document) && was.Version == state.Animations.Version) return _listed.Count > 0;
        _listedFor = (document, state.Animations.Version);
        GameAnimations game = GameAnimations.For(state.Animations.Actors, document);
        IReadOnlyList<FoundAnimations> found = AnimationSearch.Find(state.Animations.Listed(document), document, "", ClipScope.Used, game, state.Animations.Opened);
        _listed = [.. found.SelectMany(f => f.Clips.Select(c => new ClipReference(f.Entry.Path, c.Name, c.Kind)))];
        _labels = FileLabels.For(found.Select(f => f.Entry.Path));
        return _listed.Count > 0;
    }

    // The search, the two buttons and the list, which fills the room there is but for what is to follow it.
    public void Draw(float below)
    {
        ImGui.SetNextItemWidth(-1f);
        ImGui.InputTextWithHint("##search", "Search clips and files", ref _search, 96);
        ClipReference[] shown = [.. _listed.Where(c => c.Clip.Contains(_search, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(c.File).Contains(_search, StringComparison.OrdinalIgnoreCase))];
        if (ImGui.Button("Tick All")) _chosen.UnionWith(shown);
        ImGui.SameLine();
        if (ImGui.Button("Untick All")) _chosen.ExceptWith(shown);
        Rows(shown, below);
    }

    private void Rows(ClipReference[] shown, float below)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        float height = MathF.Max(Theme.RowHeight * 4f, ImGui.GetContentRegionAvail().Y - below);
        ImGui.BeginChild("clips", new System.Numerics.Vector2(0, height));
        if (shown.Length == 0) GeneralPage.Dim("No clip matches the search.");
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
}
