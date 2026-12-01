namespace BfresStudio.Core.Tests;

public sealed class ModelImportOptionsTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-10f, 0f)]
    [InlineData(23f, 45f)]
    [InlineData(-90f, -90f)]
    [InlineData(180f, 180f)]
    [InlineData(-180f, 180f)]
    [InlineData(225f, -135f)]
    [InlineData(-225f, 135f)]
    [InlineData(720f, 0f)]
    public void ATurnStaysOnAStepWithinHalfARoundEitherWay(float asked, float turned)
    {
        float stepped = ModelImportOptions.Stepped(asked);
        Assert.Equal(turned, stepped);
        Assert.Equal(turned < 0f, float.IsNegative(stepped));
    }
}
