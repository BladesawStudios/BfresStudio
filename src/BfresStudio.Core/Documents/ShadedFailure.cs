namespace BfresStudio;

/// <summary>Something the decompiled view could not do: why in a few words, all of it, and whether that leaves it with no picture of the model.</summary>
/// <remarks>The reason is for the user to read on screen and the detail, which carries the driver's whole log, is for the log file.</remarks>
public sealed record ShadedFailure(string Reason, string Detail, bool NothingToShow)
{
    private const int ReasonLength = 200;

    // A driver's log runs to pages: its first two lines say what failed.
    public static ShadedFailure Of(Exception e, bool nothingToShow)
    {
        string reason = string.Join(' ', e.Message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(2));
        if (reason.Length > ReasonLength) reason = reason[..ReasonLength].TrimEnd() + "...";
        return new ShadedFailure(reason, e.ToString(), nothingToShow);
    }
}
