namespace BfresStudio.Core.Tests;

public sealed class FileLabelsTests
{
    [Fact]
    public void FilesOfOneNameAreToldApartByTheirFolders()
    {
        string game = "C:/dump/romfs/Model/Fish.anim.bfres", mod = @"C:\mods\Bigger Fish\romfs\Model\Fish.anim.bfres", other = "C:/dump/romfs/Model/Bird.anim.bfres";
        IReadOnlyDictionary<string, string> labels = FileLabels.For([game, mod, other, game]);
        Assert.Equal("[dump] Fish.anim.bfres", labels[game]);
        Assert.Equal("[Bigger Fish] Fish.anim.bfres", labels[mod]);
        Assert.Equal("Bird.anim.bfres", labels[other]);
    }
}
