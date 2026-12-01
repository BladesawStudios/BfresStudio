namespace BfresStudio;

/// <summary>The user's preferences: how the viewport is navigated and how sensitive it is, which game romfs folders to use, and how updates are looked for.</summary>
/// <remarks>Every setter raises <see cref="Changed"/> when the value actually changes, which the app uses to save them. Values are clamped to the ranges the preferences window offers.</remarks>
public sealed class StudioSettings
{
    private NavigationStyle _navigation;
    private float _orbitSensitivity = 1f, _zoomSpeed = 1f, _flySpeed = 1f;
    private bool _fastShadedPreview, _supersampling, _fieldHaze, _invertZoom;
    private readonly List<string> _romfsPaths = [];

    public StudioSettings() => Updates.Changed += () => Changed?.Invoke();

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
