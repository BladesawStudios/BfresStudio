namespace BfresStudio.Core.Tests;

public sealed class ShadedFailureTests
{
    private static ShadedFailure Of(string message) => ShadedFailure.Of(new InvalidOperationException(message), true);

    [Fact]
    public void OnlyTheFirstTwoLinesAreTheReason()
    {
        ShadedFailure failure = Of("Failed to compile 'a.frag':\r\n\n0(1) : error C0000\n0(2) : error C0001");
        Assert.Equal("Failed to compile 'a.frag': 0(1) : error C0000", failure.Reason);
        Assert.Contains("C0001", failure.Detail);
    }

    [Fact]
    public void ALongReasonIsCutShort()
    {
        string reason = Of(new string('x', 500)).Reason;
        Assert.EndsWith("...", reason);
        Assert.True(reason.Length < 210);
    }
}
