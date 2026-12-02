namespace BfresStudio;

/// <summary>The user's preferences: how the viewport is navigated and how sensitive it is, which game romfs folders to use, and how updates are looked for.</summary>
/// <remarks>Every setter raises <see cref="Changed"/> when the value actually changes, which the app uses to save them. Values are clamped to the ranges the preferences window offers.</remarks>
public sealed class StudioSettings
{
    private NavigationStyle _navigation;
    private float _orbitSensitivity = 1f, _zoomSpeed = 1f, _flySpeed = 1f;
    private bool _fastShadedPreview, _supersampling, _fieldHaze, _invertZoom;
    private readonly List<string> _romfsPaths = [], _recent = [], _session = [];
    private float _guiScale, _textSize = DefaultTextSize, _leftWidth, _rightWidth;
    private bool _reopenLast = true;
    private System.Numerics.Vector3? _background;
    private WindowPlacement? _window;

    public StudioSettings() => Updates.Changed += () => Changed?.Invoke();

    public const float DefaultTextSize = 14f;

    // How many files the recent list holds.
    public const int RecentLimit = 10;

    public event Action? Changed;

    public UpdateSettings Updates { get; } = new();

    public NavigationStyle Navigation
    {
        get => _navigation;
        set => Set(ref _navigation, value);
    }

    public float OrbitSensitivity
    {
        get => _orbitSensitivity;
        set => Set(ref _orbitSensitivity, Math.Clamp(value, 0.2f, 3f));
    }

    public float ZoomSpeed
    {
        get => _zoomSpeed;
        set => Set(ref _zoomSpeed, Math.Clamp(value, 0.2f, 3f));
    }

    public float FlySpeed
    {
        get => _flySpeed;
        set => Set(ref _flySpeed, Math.Clamp(value, 0.1f, 5f));
    }

    public bool InvertZoom
    {
        get => _invertZoom;
        set => Set(ref _invertZoom, value);
    }

    // 0 follows the operating system; otherwise the multiple of the usual size the whole interface is drawn at.
    public float GuiScale
    {
        get => _guiScale;
        set => Set(ref _guiScale, value <= 0f ? 0f : Math.Clamp(value, 0.75f, 3f));
    }

    public float TextSize
    {
        get => _textSize;
        set => Set(ref _textSize, Math.Clamp(value, 11f, 22f));
    }

    // Null for the default gradient.
    public System.Numerics.Vector3? ViewportBackground
    {
        get => _background;
        set
        {
            if (_background == value) return;
            _background = value;
            Changed?.Invoke();
        }
    }

    // Where the window was left, null before it has been.
    public WindowPlacement? Window
    {
        get => _window;
        set
        {
            if (_window == value) return;
            _window = value;
            Changed?.Invoke();
        }
    }

    // 0 for the layout's own width.
    public float LeftWidth
    {
        get => _leftWidth;
        set => Set(ref _leftWidth, Math.Max(value, 0f));
    }

    public float RightWidth
    {
        get => _rightWidth;
        set => Set(ref _rightWidth, Math.Max(value, 0f));
    }

    // Opens the files that were open when the studio last closed.
    public bool ReopenLast
    {
        get => _reopenLast;
        set => Set(ref _reopenLast, value);
    }

    // Newest first, without repeats.
    public IReadOnlyList<string> RecentFiles => _recent.ToArray();

    // The files that were open at the last close, in tab order.
    public IReadOnlyList<string> LastSession => _session.ToArray();

    public void AddRecent(string path)
    {
        string clean = (path ?? "").Trim();
        if (clean.Length == 0) return;
        _recent.RemoveAll(p => Same(p, clean));
        _recent.Insert(0, clean);
        if (_recent.Count > RecentLimit) _recent.RemoveRange(RecentLimit, _recent.Count - RecentLimit);
        Changed?.Invoke();
    }

    public void ForgetRecent(string path)
    {
        if (_recent.RemoveAll(p => Same(p, path)) > 0) Changed?.Invoke();
    }

    public void ClearRecent()
    {
        if (_recent.Count == 0) return;
        _recent.Clear();
        Changed?.Invoke();
    }

    public void SetSession(IEnumerable<string> paths)
    {
        string[] next = [.. paths.Where(p => !string.IsNullOrWhiteSpace(p))];
        if (next.SequenceEqual(_session)) return;
        _session.Clear();
        _session.AddRange(next);
        Changed?.Invoke();
    }

    // Read from the saved file, which sets no change.
    internal void Restore(IEnumerable<string> recent, IEnumerable<string> session)
    {
        _recent.Clear();
        _recent.AddRange(recent.Where(p => !string.IsNullOrWhiteSpace(p)).Take(RecentLimit));
        _session.Clear();
        _session.AddRange(session.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private TextureGame? _gameOverride;

    // Null lets the open file decide.
    public TextureGame? GameOverride
    {
        get => _gameOverride;
        set
        {
            if (_gameOverride == value) return;
            _gameOverride = value;
            Changed?.Invoke();
        }
    }

    // A smaller picture while the camera moves. Off by default.
    public bool FastShadedPreview
    {
        get => _fastShadedPreview;
        set => Set(ref _fastShadedPreview, value);
    }

    // Draws at twice the size and averages down.
    public bool Supersampling
    {
        get => _supersampling;
        set => Set(ref _supersampling, value);
    }

    // The outdoor haze of Tears of the Kingdom.
    public bool FieldHaze
    {
        get => _fieldHaze;
        set => Set(ref _fieldHaze, value);
    }

    // Tried in order for dictionaries. A snapshot, safe for background tasks.
    public IReadOnlyList<string> RomfsPaths => _romfsPaths.ToArray();

    // False when empty or already listed, ignoring case and a trailing separator.
    public bool AddRomfsPath(string path)
    {
        string clean = Clean(path);
        if (clean.Length == 0 || HasRomfsPath(clean)) return false;
        _romfsPaths.Add(clean);
        Changed?.Invoke();
        return true;
    }

    public bool RemoveRomfsPath(string path)
    {
        int index = _romfsPaths.FindIndex(p => Same(p, path));
        if (index < 0) return false;
        _romfsPaths.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }

    public bool HasRomfsPath(string path) => _romfsPaths.Any(p => Same(p, path));

    private static string Clean(string? path) => (path ?? "").Trim().TrimEnd('/', '\\');

    private static bool Same(string a, string b) => string.Equals(Clean(a).Replace('\\', '/'), Clean(b).Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private void Set<T>(ref T field, T value) where T : struct
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke();
    }
}
