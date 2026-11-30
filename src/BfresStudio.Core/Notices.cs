namespace BfresStudio;

/// <summary>Something to tell the user without stopping them.</summary>
public sealed class Notice(string title, string body)
{
    public string Title { get; } = title;

    public string Body { get; } = body;
}

/// <summary>The notice on screen. A newer one takes its place.</summary>
public sealed class Notices
{
    public Notice? Current { get; private set; }

    public void Show(Notice notice) => Current = notice;

    public void Dismiss() => Current = null;
}
