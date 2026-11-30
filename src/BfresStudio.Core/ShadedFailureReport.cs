namespace BfresStudio;

/// <summary>Tells the user when the decompiled view fails, and turns that view off when it is left with nothing to show.</summary>
/// <remarks>
/// <see cref="Follow"/> runs once a frame. A failure is written to the log and shown as a notice that names the graphics card and what the view requires. A reason already given for the open file is
/// not given again unless the view has to be turned off for it, so a model whose materials all fail the same way says so once.
/// </remarks>
public sealed class ShadedFailureReport
{
    private const string Title = "Decompiled game shaders couldn't run";

    private readonly StudioState _state;
    private readonly Notices _notices;
    private readonly string _card, _log;
    private string? _given;

    public ShadedFailureReport(StudioState state, Notices notices, string card, string log)
    {
        (_state, _notices, _card, _log) = (state, notices, card, log);
        state.DocumentChanged += () => _given = null;
    }

    public void Follow()
    {
        if (_state.Shaded?.TakeFailure() is not { } failure) return;
        bool turnedOff = failure.NothingToShow && _state.Viewport.Mode == RenderMode.Shaded;
        if (!turnedOff && failure.Reason == _given) return;
        if (turnedOff) _state.Viewport.Mode = RenderMode.Textured;
        _given = failure.Reason;
        bool logged = ShadedLog.Append(_log, _card, failure);
        string body = $"{failure.Reason}\n\nGraphics card: {_card}\nThe decompiled view requires {GraphicsRequirement.Name}.";
        if (turnedOff) body += "\nThe viewport is back to the textured view.";
        if (logged) body += $"\n\nDetails are in {_log}";
        _notices.Show(new Notice(Title, body));
    }
}
