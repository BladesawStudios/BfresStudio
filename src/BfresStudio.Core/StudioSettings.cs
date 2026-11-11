namespace BfresStudio;

/// <summary>The user's preferences: how the viewport is navigated and how sensitive it is, and which folders hold the game dictionaries their compressed files need.</summary>
/// <remarks>Every setter raises <see cref="Changed"/> when the value actually changes, which the app uses to save them. Values are clamped to the ranges the preferences window offers.</remarks>
public sealed class StudioSettings
{
    private NavigationStyle _navigation;
    private float _orbitSensitivity = 1f, _zoomSpeed = 1f, _flySpeed = 1f;
    private bool _invertZoom;
    private readonly List<string> _dictionarySources = [];

    public event Action? Changed;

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

    /// <summary>The romfs folders whose Pack/ZsDic.pack.zs dictionaries are tried, in order, on a compressed file; a snapshot, so it is safe to hand to a background task.</summary>
    /// <remarks>The Shaded render mode also reads shaders and textures from the first one that exists.</remarks>
    public IReadOnlyList<string> DictionarySources => _dictionarySources.ToArray();

    /// <summary>Adds a folder to the dictionary sources; false when it is empty or already there (compared without case and ignoring a trailing separator).</summary>
    public bool AddDictionarySource(string path)
    {
        string clean = Clean(path);
        if (clean.Length == 0 || HasDictionarySource(clean)) return false;
        _dictionarySources.Add(clean);
        Changed?.Invoke();
        return true;
    }

    public bool RemoveDictionarySource(string path)
    {
        int index = _dictionarySources.FindIndex(p => Same(p, path));
        if (index < 0) return false;
        _dictionarySources.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }

    public bool HasDictionarySource(string path) => _dictionarySources.Any(p => Same(p, path));

    private static string Clean(string? path) => (path ?? "").Trim().TrimEnd('/', '\\');

    private static bool Same(string a, string b) => string.Equals(Clean(a).Replace('\\', '/'), Clean(b).Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private void Set<T>(ref T field, T value) where T : struct
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke();
    }
}
