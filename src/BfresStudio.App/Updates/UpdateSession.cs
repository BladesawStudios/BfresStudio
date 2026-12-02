using System.ComponentModel;
using System.Diagnostics;

namespace BfresStudio;

/// <summary>The updating of one run of the studio: what changed in the version that now runs, looking for a newer one, and installing it.</summary>
/// <remarks>
/// A published build looks when it starts, at most once a day and unless the user turned that off, and says nothing when it cannot or when the user skipped the version found. A look the user asks for always
/// says what it found. Only the installed copy offers to install; any other offers the release's page.
/// </remarks>
internal sealed class UpdateSession
{
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromDays(1);

    private readonly StudioState _state;
    private readonly UpdateChecker _checker;
    private readonly UpdateInstalling _installing;
    private readonly Awaited _check = new();

    public UpdateSession(StudioState state, Action exit)
    {
        HttpClient http = UpdateChecker.CreateClient();
        _state = state;
        _checker = new UpdateChecker(http, AppVersion.Current, OperatingSystem.IsLinux());
        _installing = new UpdateInstalling(state, http, exit);
        state.Updates.CheckRequested += () => Check(true);
        state.Updates.PageRequested += Browse;
    }

    // Called once the preferences are loaded.
    public void Start()
    {
        if (InstallFolder.Is(AppContext.BaseDirectory))
        {
            UpdateDownloader.Discard(InstallFolder.Staging);
            // Whoever starts the installed copy directly still gets it into the menu.
            MenuEntry.Ensure(AppContext.BaseDirectory);
            Announce();
        }

        UpdateSettings settings = _state.Settings.Updates;
        bool due = settings.LastChecked is not { } last || (DateTime.UtcNow - last).Duration() >= BetweenLooks;
        if (settings.CheckAtStart && due && ReleaseFiles.Read(AppContext.BaseDirectory) is not null) Check(false);
    }

    public void Advance()
    {
        _check.Advance();
        _installing.Advance();
    }

    // Release notes show once after the installed copy changes version. Copies run from elsewhere leave the record alone.
    private void Announce()
    {
        UpdateSettings settings = _state.Settings.Updates;
        string? seen = settings.Seen;
        if (seen == AppVersion.Text) return;
        settings.Seen = AppVersion.Text;
        if (seen is null) return;
        string changelog = Path.Combine(AppContext.BaseDirectory, "CHANGELOG.md");
        if (File.Exists(changelog) && ChangelogReader.Section(File.ReadAllText(changelog), AppVersion.Current) is { } section)
            _state.Updates.Announce(new WhatsNew(AppVersion.Text, section));
    }

    private void Check(bool asked)
    {
        _state.Updates.Checking = true;
        if (asked) Say("Checking for updates...", true);
        _check.Start(Task.Run(() => _checker.CheckAsync()), found => Found(found, asked), _ =>
        {
            _state.Updates.Checking = false;
            Say("GitHub could not be reached to look for updates.", asked);
        });
    }

    private void Found(UpdateCheck check, bool asked)
    {
        _state.Updates.Checking = false;
        _state.Settings.Updates.LastChecked = DateTime.UtcNow;
        if (check.Update is not { } update)
        {
            Say(check.Published ? $"BfresStudio {AppVersion.Text} is up to date." : "No release has been published.", asked);
            return;
        }

        string version = update.Version.ToString(3);
        Say($"Version {version} is available.", asked);
        if (!asked && _state.Settings.Updates.Skipped == version) return;
        if (asked) _state.SettingsOpen = false;
        _state.Updates.Present(update, InstallFolder.Is(AppContext.BaseDirectory));
    }

    // Shown in the preferences, and in the status bar if the user asked.
    private void Say(string status, bool aloud)
    {
        _state.Updates.Status = status;
        if (aloud) _state.Message = status;
    }

    private void Browse(string page)
    {
        try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { _state.Message = $"No browser could be opened. The page is {page}"; }
    }
}
