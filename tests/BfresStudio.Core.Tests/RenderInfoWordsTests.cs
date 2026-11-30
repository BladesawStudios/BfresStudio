namespace BfresStudio.Core.Tests;

public sealed class RenderInfoWordsTests
{
    [Fact]
    public void ARenderInfoOffersTheWordsTheGamesUseAndAnUnknownOneNone()
    {
        Assert.Equal(["opaque", "mask", "translucent", "custom"], RenderInfoWords.Of("gsys_render_state_mode"));
        Assert.Equal(["false", "true"], RenderInfoWords.Of("gsys_depth_test_write"));
        Assert.Empty(RenderInfoWords.Of("gsys_bake_group"));
    }

    [Fact]
    public void OnlyTheRenderInfosThatStandForShaderOptionsChooseTheShader()
    {
        Assert.True(RenderInfoWords.ChoosesShader("gsys_alpha_test_enable"));
        Assert.False(RenderInfoWords.ChoosesShader("gsys_depth_test_func"));
    }
}
