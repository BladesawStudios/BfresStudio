using System.Text.Json;

namespace BfresStudio;

/// <summary>Reads and writes <see cref="StudioSettings"/> as a small JSON file in the user's application data folder.</summary>
/// <remarks>
/// A missing or unreadable file gives the defaults rather than an error: preferences are a convenience and must never stop the tool from starting. Unknown fields are ignored and
/// out-of-range values are clamped by the settings themselves, so a file edited by hand or written by another version still loads.
/// </remarks>
public static class SettingsStore
{
    private sealed record Stored(string? Navigation, float? OrbitSensitivity, float? ZoomSpeed, float? FlySpeed, bool? InvertZoom, string[]? RomfsPaths, bool? FastShadedPreview = null, string[]? DictionarySources = null, string? RomfsPath = null, string? GameOverride = null, bool? Supersampling = null, bool? FieldHaze = null, bool? CheckForUpdates = null, DateTime? LastUpdateCheck = null, string? SkippedVersion = null, string? SeenVersion = null, float? GuiScale = null, float? TextSize = null, float[]? ViewportBackground = null, WindowPlacement? Window = null, float? LeftWidth = null, float? RightWidth = null, bool? ReopenLast = null, string[]? RecentFiles = null, string[]? LastSession = null);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public static string DefaultPath => Path.Combine(UserFolders.Studio, "settings.json");

    public static void Load(StudioSettings settings, string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            Stored? stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path), Options);
            if (stored is null) return;
            if (Enum.TryParse(stored.Navigation, true, out NavigationStyle style)) settings.Navigation = style;
            if (stored.OrbitSensitivity is { } orbit) settings.OrbitSensitivity = orbit;
            if (stored.ZoomSpeed is { } zoom) settings.ZoomSpeed = zoom;
            if (stored.FlySpeed is { } fly) settings.FlySpeed = fly;
            if (stored.InvertZoom is { } invert) settings.InvertZoom = invert;
            if (stored.FastShadedPreview is { } fast) settings.FastShadedPreview = fast;
            if (stored.Supersampling is { } supersampling) settings.Supersampling = supersampling;
            if (stored.FieldHaze is { } haze) settings.FieldHaze = haze;
            settings.GameOverride = Enum.TryParse(stored.GameOverride, out TextureGame game) ? game : null;
            foreach (string source in (stored.RomfsPaths ?? []).Concat(stored.DictionarySources ?? [])) settings.AddRomfsPath(source); // Read under an older name
            if (stored.RomfsPath is { } romfs) settings.AddRomfsPath(romfs); // Older settings held a single game folder
            if (stored.GuiScale is { } gui) settings.GuiScale = gui;
            if (stored.TextSize is { } text) settings.TextSize = text;
            if (stored.ViewportBackground is { Length: 3 } color) settings.ViewportBackground = new System.Numerics.Vector3(color[0], color[1], color[2]);
            if (stored.Window is { Width: > 100, Height: > 100 } window) settings.Window = window;
            if (stored.LeftWidth is { } left) settings.LeftWidth = left;
            if (stored.RightWidth is { } right) settings.RightWidth = right;
            if (stored.ReopenLast is { } reopen) settings.ReopenLast = reopen;
            settings.Restore(stored.RecentFiles ?? [], stored.LastSession ?? []);
            if (stored.CheckForUpdates is { } check) settings.Updates.CheckAtStart = check;
            (settings.Updates.LastChecked, settings.Updates.Skipped, settings.Updates.Seen) = (stored.LastUpdateCheck, stored.SkippedVersion, stored.SeenVersion);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }
    }

    // False when the file couldn't be written.
    public static bool Save(StudioSettings settings, string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            UpdateSettings updates = settings.Updates;
            Stored stored = new(settings.Navigation.ToString(), settings.OrbitSensitivity, settings.ZoomSpeed, settings.FlySpeed, settings.InvertZoom, [.. settings.RomfsPaths], settings.FastShadedPreview, GameOverride: settings.GameOverride?.ToString(), Supersampling: settings.Supersampling, FieldHaze: settings.FieldHaze,
                GuiScale: settings.GuiScale, TextSize: settings.TextSize, ViewportBackground: settings.ViewportBackground is { } color ? [color.X, color.Y, color.Z] : null, Window: settings.Window, LeftWidth: settings.LeftWidth, RightWidth: settings.RightWidth,
                ReopenLast: settings.ReopenLast, RecentFiles: [.. settings.RecentFiles], LastSession: [.. settings.LastSession],
                CheckForUpdates: updates.CheckAtStart, LastUpdateCheck: updates.LastChecked, SkippedVersion: updates.Skipped, SeenVersion: updates.Seen);
            File.WriteAllText(path, JsonSerializer.Serialize(stored, Options));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
