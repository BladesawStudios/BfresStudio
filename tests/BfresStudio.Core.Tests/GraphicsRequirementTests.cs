namespace BfresStudio.Core.Tests;

public sealed class GraphicsRequirementTests
{
    [Fact]
    public void TheStartupMessageNamesWhatIsRequiredAndWhy()
    {
        string message = GraphicsRequirement.StartupMessage("The driver is too old.");

        Assert.Contains("require OpenGL 4.5", message);
        Assert.EndsWith("The driver is too old.", message);
    }
}
