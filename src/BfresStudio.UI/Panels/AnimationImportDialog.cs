using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the user says which animations of a picked file to take in, where each goes and whether it loops.</summary>
/// <remarks>An animation the picked file leaves as the game has it starts out unticked. An animation goes in place of the one of its name in the file picked for it, or joins that file's where it has none. What could not be taken from the picked file is said under the row it concerns.</remarks>
public sealed class AnimationImportDialog(StudioState state)
{
    private readonly Dialog _window = new(Theme.ImportMinimum);
    private PendingImport? _shown;
    private bool[] _include = [], _loop = [];
    private int[] _target = [];
    private IReadOnlyDictionary<string, string> _labels = new Dictionary<string, string>();

    public void Draw(Vector2 window)
    {
        AnimationExchange exchange = state.Animations.Exchange;
        if (exchange.Pending is not { } pending)
        {
            _window.Away();
            _shown = null;
            return;
        }

        if (!ReferenceEquals(_shown, pending)) Start(pending);
        if (!_window.Begin("Import Animations", window, Theme.ImportDialog))
        {
            exchange.Pending = null;
            return;
        }

        FilePath.Draw(pending.Path);
        ReadFor(exchange, pending);
        foreach (string note in pending.Notes) Note.Draw(note, Theme.KeyMark);
        float height = MathF.Max(Theme.RowHeight * 4f, ImGui.GetContentRegionAvail().Y - Theme.DialogFooter);
        ImGui.BeginChild("offers", new Vector2(0, height), ImGuiChildFlags.Border);
        for (int i = 0; i < pending.Offers.Count; i++)
        {
            ImGui.PushID(i);
            Row(pending, i);
            ImGui.PopID();
        }

        ImGui.EndChild();
        Note.Draw("Other files are written right away; game files go to your mod folder.");
        Footer(exchange, pending);
        _window.End();
    }

    // Another model has the file read again for it; the window comes back with what that one takes.
    private void ReadFor(AnimationExchange exchange, PendingImport pending)
    {
        int model = pending.Model;
        if (state.Document is not { } document || !ModelCombo.Row(document, ref model)) return;
        _window.Close();
        exchange.Pending = null;
        exchange.RequestImport(pending.Path, model);
    }

    private void Start(PendingImport pending)
    {
        _shown = pending;
        _include = [.. pending.Offers.Select(o => !o.Imported.Unchanged)];
        _loop = [.. pending.Offers.Select(o => o.Imported.Clip.Loop)];
        _target = [.. pending.Offers.Select(o => Math.Max(0, pending.Targets.ToList().IndexOf(o.Target)))];
        _labels = FileLabels.For(pending.Targets);
    }

    private void Row(PendingImport pending, int i)
    {
        ImportOffer offer = pending.Offers[i];
        AnimationClip clip = offer.Imported.Clip;
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.Checkbox(Props.Elide(clip.Name, width * 0.28f), ref _include[i]);
        if (ImGui.IsItemHovered()) Tooltip.Show($"{clip.Name}\n{Words.Count(clip.FrameCount, "frame")}");
        ImGui.SameLine(width * 0.34f);
        GeneralPage.Dim(clip.Kind.Label());
        ImGui.SameLine(width * 0.5f);
        ImGui.SetNextItemWidth(width * 0.39f);
        string[] choices = [.. pending.Targets.Select(t => $"{(offer.HeldBy.Contains(t) ? "Replace in" : "Add to")} {_labels[t]}")];
        ImGui.Combo("##target", ref _target[i], choices, choices.Length);
        if (ImGui.IsItemHovered() && _target[i] < pending.Targets.Count) Tooltip.Show(pending.Targets[_target[i]]);
        ImGui.SameLine();
        ImGui.Checkbox("Loop", ref _loop[i]);
        if (offer.Imported.Unchanged) GeneralPage.Dim("Unchanged.");
        foreach (string note in offer.Imported.Notes) Note.Draw(note, Theme.KeyMark);
    }

    private void Footer(AnimationExchange exchange, PendingImport pending)
    {
        int picked = pending.Targets.Count == 0 ? 0 : _include.Count(x => x);
        ImGui.BeginDisabled(picked == 0);
        if (ImGui.Button($"Import {Words.Count(picked, "Animation")}", Theme.DialogWideButton))
        {
            _window.Close();
            exchange.Accept([.. pending.Offers.Select((o, i) => (o, i)).Where(x => _include[x.i])
                .Select(x => new ClipPlacement(x.o.Imported.Clip with { Loop = _loop[x.i] }, pending.Targets[_target[x.i]]))]);
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton))
        {
            _window.Close();
            exchange.Pending = null;
        }
    }
}
