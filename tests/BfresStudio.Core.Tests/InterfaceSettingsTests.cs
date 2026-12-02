using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class InterfaceSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bfres-interface-" + Guid.NewGuid().ToString("N"));
    private string File => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void TheInterfaceChoicesSurviveASaveAndALoad()
    {
        StudioSettings saved = new() { GuiScale = 1.5f, TextSize = 17f, ViewportBackground = new Vector3(0.1f, 0.2f, 0.3f), ReopenLast = false, LeftWidth = 280f, RightWidth = 410f };
        saved.Window = new WindowPlacement(10, 20, 1500, 900, true);
        saved.AddRecent("D:/a.bfres");
        saved.AddRecent("D:/b.bfres");
        saved.SetSession(["D:/b.bfres", "D:/c.bfres"]);
        Assert.True(SettingsStore.Save(saved, File));
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(1.5f, loaded.GuiScale);
        Assert.Equal(17f, loaded.TextSize);
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), loaded.ViewportBackground);
        Assert.False(loaded.ReopenLast);
        Assert.Equal((280f, 410f), (loaded.LeftWidth, loaded.RightWidth));
        Assert.Equal(new WindowPlacement(10, 20, 1500, 900, true), loaded.Window);
        Assert.Equal(["D:/b.bfres", "D:/a.bfres"], loaded.RecentFiles);
        Assert.Equal(["D:/b.bfres", "D:/c.bfres"], loaded.LastSession);
    }

    [Fact]
    public void AnOlderFileWithoutThemLeavesTheDefaults()
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, "{ \"Navigation\": \"Unity\" }");
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(0f, loaded.GuiScale);
        Assert.Equal(StudioSettings.DefaultTextSize, loaded.TextSize);
        Assert.Null(loaded.ViewportBackground);
        Assert.Null(loaded.Window);
        Assert.False(loaded.ReopenLast);
        Assert.Empty(loaded.RecentFiles);
    }

    [Fact]
    public void TheScaleAndTheTextSizeStayInRange()
    {
        StudioSettings settings = new() { GuiScale = 9f, TextSize = 2f };
        Assert.Equal(3f, settings.GuiScale);
        Assert.Equal(11f, settings.TextSize);
        settings.GuiScale = -4f;
        Assert.Equal(0f, settings.GuiScale);
        settings.GuiScale = 0.1f;
        Assert.Equal(0.75f, settings.GuiScale);
        settings.TextSize = 80f;
        Assert.Equal(22f, settings.TextSize);
    }

    [Fact]
    public void RecentFilesAreNewestFirstWithoutRepeatsAndLimited()
    {
        StudioSettings settings = new();
        for (int i = 0; i < StudioSettings.RecentLimit + 4; i++) settings.AddRecent($"D:/f{i}.bfres");
        settings.AddRecent("D:/f5.bfres");
        Assert.Equal(StudioSettings.RecentLimit, settings.RecentFiles.Count);
        Assert.Equal("D:/f5.bfres", settings.RecentFiles[0]);
        Assert.Single(settings.RecentFiles, p => p == "D:/f5.bfres");
        settings.ForgetRecent("D:/f5.bfres");
        Assert.DoesNotContain("D:/f5.bfres", settings.RecentFiles);
        settings.ClearRecent();
        Assert.Empty(settings.RecentFiles);
    }

    [Fact]
    public void AColourPickedIsNotTheDefaultAndResetsToIt()
    {
        StudioSettings settings = new();
        int fired = 0;
        settings.Changed += () => fired++;
        settings.ViewportBackground = new Vector3(1, 0, 0);
        settings.ViewportBackground = new Vector3(1, 0, 0);
        settings.ViewportBackground = null;
        Assert.Equal(2, fired);
    }
}
