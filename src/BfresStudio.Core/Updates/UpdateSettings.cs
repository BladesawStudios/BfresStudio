namespace BfresStudio;

/// <summary>What the studio remembers about updates: whether it looks for them when it starts, and what it last saw.</summary>
/// <remarks>It is part of <see cref="StudioSettings"/>. Every setter raises <see cref="Changed"/> when the value changes.</remarks>
public sealed class UpdateSettings
{
    private bool _checkAtStart = true;
    private DateTime? _lastChecked;
    private string? _skipped, _seen;

    public event Action? Changed;

    public bool CheckAtStart
    {
        get => _checkAtStart;
        set => Set(ref _checkAtStart, value);
    }

    // UTC.
    public DateTime? LastChecked
    {
        get => _lastChecked;
        set => Set(ref _lastChecked, value);
    }

    // The version the user chose to skip.
    public string? Skipped
    {
        get => _skipped;
        set => Set(ref _skipped, value);
    }

    // The last version run, so release notes show once after an update.
    public string? Seen
    {
        get => _seen;
        set => Set(ref _seen, value);
    }

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke();
    }
}
