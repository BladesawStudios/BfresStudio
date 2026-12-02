namespace BfresStudio;

/// <summary>What changed in a version, to be shown once it is running.</summary>
/// <remarks>The text is plain.</remarks>
public sealed record WhatsNew(string Version, string Notes);

/// <summary>What the interface shows of updates, and what the user asks of them.</summary>
/// <remarks>
/// The app answers the requests: it looks for releases, downloads the one on offer and puts it in place. <see cref="Offer"/> is on screen while it is set, with <see cref="Downloaded"/> saying how far its
/// download has come; <see cref="Status"/> keeps what the last look found.
/// </remarks>
public sealed class UpdateState(UpdateSettings settings)
{
    public UpdateInfo? Offer { get; private set; }

    public bool Installable { get; private set; }

    // 0 to 1 while downloading, else null.
    public float? Downloaded { get; private set; }

    public bool Checking { get; set; }

    public string? Status { get; set; }

    public WhatsNew? News { get; private set; }

    public event Action? CheckRequested;

    public event Action<UpdateInfo>? InstallRequested;

    public event Action? CancelRequested;

    public event Action<string>? PageRequested;

    public void RequestCheck()
    {
        if (!Checking && Downloaded is null) CheckRequested?.Invoke();
    }

    public void Present(UpdateInfo update, bool installable)
    {
        if (Downloaded is not null) return;
        (Offer, Installable) = (update, installable && update.DownloadUrl is not null);
    }

    public void Install()
    {
        if (Offer is not { } offer || !Installable || Downloaded is not null) return;
        Downloaded = 0f;
        InstallRequested?.Invoke(offer);
    }

    public void Progress(float done)
    {
        if (Downloaded is not null) Downloaded = Math.Clamp(done, 0f, 1f);
    }

    // The offer stays up for another try unless the install is under way.
    public void DownloadEnded(bool arrived)
    {
        Downloaded = null;
        if (arrived) Offer = null;
    }

    public void Cancel()
    {
        if (Downloaded is not null) CancelRequested?.Invoke();
    }

    public void Later() => Offer = null;

    public void Skip()
    {
        if (Offer is { } offer) settings.Skipped = offer.Version.ToString(3);
        Offer = null;
    }

    public void ShowPage()
    {
        if (Offer is { } offer) PageRequested?.Invoke(offer.PageUrl);
    }

    // A link in the notes opens in the browser, if it is a web address.
    public void OpenLink(string url)
    {
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) PageRequested?.Invoke(url);
    }

    public void Announce(WhatsNew news) => News = news;

    public void CloseNews() => News = null;
}
