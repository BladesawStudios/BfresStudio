namespace BfresStudio.Shaded.King.Tests;

public sealed class FailureReportsTests
{
    private readonly FailureReports _failures = new();

    [Fact]
    public void AFailureIsTakenOnce()
    {
        Assert.Null(_failures.Take());
        _failures.Report(new InvalidOperationException("first"), false);
        _failures.Report(new InvalidOperationException("second"), false);
        Assert.Equal("second", _failures.Take()!.Reason);
        Assert.Null(_failures.Take());
    }

    [Fact]
    public void OneThatLeavesNothingToShowIsNotDisplacedByOneThatDoesNot()
    {
        _failures.Report(new InvalidOperationException("thumbnail"), false);
        _failures.Report(new InvalidOperationException("model"), true);
        _failures.Report(new InvalidOperationException("another thumbnail"), false);
        ShadedFailure taken = _failures.Take()!;
        Assert.Equal("model", taken.Reason);
        Assert.True(taken.NothingToShow);
    }

    [Fact]
    public void WhatIsForgottenIsNotTaken()
    {
        _failures.Report(new InvalidOperationException("first"), true);
        _failures.Forget();
        Assert.Null(_failures.Take());
    }
}
