namespace BfresStudio.Core.Tests;

public sealed class AnimationExchangeTests
{
    [Fact]
    public void WhatIsAcceptedGoesToTheModelItWasReadFor()
    {
        AnimationExchange exchange = new();
        int? model = null;
        exchange.ImportAccepted += (into, _) => model = into;
        exchange.Pending = new PendingImport("clips.glb", 2, [], [], []);
        exchange.Accept([]);
        Assert.Equal(2, model);
        Assert.Null(exchange.Pending);
    }
}
