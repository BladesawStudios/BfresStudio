namespace BfresStudio;

/// <summary>Something to tell the user without stopping them.</summary>
public sealed class Notice(string title, string body)
{
    public string Title { get; } = title;

    public string Body { get; } = body;
}

/// <summary>The notice on screen.</summary>
/// <remarks>There is room for one, so a newer notice takes its place.</remarks>
public sealed class Notices
{
    public Notice? Current { get; private set; }

    public void Show(Notice notice) => Current = notice;

    public void Dismiss() => Current = null;
}
