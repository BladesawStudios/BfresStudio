namespace BfresStudio.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bfresstudio-tests-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_folder, "nested", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void SettingsSurviveASaveAndALoad()
    {
        StudioSettings saved = new() { Navigation = NavigationStyle.Unity, OrbitSensitivity = 1.5f, ZoomSpeed = 0.7f, FlySpeed = 2.5f, InvertZoom = true };
        saved.AddRomfsPath("D:/a");
        saved.AddRomfsPath("D:/b/");
        Assert.True(SettingsStore.Save(saved, File));
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(NavigationStyle.Unity, loaded.Navigation);
        Assert.Equal(1.5f, loaded.OrbitSensitivity);
        Assert.Equal(0.7f, loaded.ZoomSpeed);
        Assert.Equal(2.5f, loaded.FlySpeed);
        Assert.True(loaded.InvertZoom);
        Assert.Equal(["D:/a", "D:/b"], loaded.RomfsPaths);
    }

    [Fact]
    public void AMissingFileLeavesTheDefaults()
    {
        StudioSettings settings = new();
        SettingsStore.Load(settings, File);
        Assert.Equal(NavigationStyle.Blender, settings.Navigation);
        Assert.Equal(1f, settings.OrbitSensitivity);
    }

    [Fact]
    public void ACorruptFileLeavesTheDefaultsInsteadOfFailing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "{ not json");
        StudioSettings settings = new();
        SettingsStore.Load(settings, File);
        Assert.Equal(NavigationStyle.Blender, settings.Navigation);
    }

    [Fact]
    public void AnUnknownStyleNameOrOutOfRangeNumberIsIgnoredOrClamped()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, """{ "Navigation": "Maya", "OrbitSensitivity": 99, "ZoomSpeed": -4, "Extra": 1 }""");
        StudioSettings settings = new();
        SettingsStore.Load(settings, File);
        Assert.Equal(NavigationStyle.Blender, settings.Navigation);
        Assert.Equal(3f, settings.OrbitSensitivity);
        Assert.Equal(0.2f, settings.ZoomSpeed);
    }

    [Fact]
    public void ChangedFiresOnlyWhenAValueActuallyChanges()
    {
        StudioSettings settings = new();
        int fired = 0;
        settings.Changed += () => fired++;
        settings.Navigation = NavigationStyle.Blender;
        settings.InvertZoom = false;
        Assert.Equal(0, fired);
        settings.Navigation = NavigationStyle.Unity;
        settings.ZoomSpeed = 2f;
        Assert.Equal(2, fired);
    }

    [Fact]
    public void ADictionarySourceIsAddedOnceWhateverItsCaseOrTrailingSlash()
    {
        StudioSettings settings = new();
        int changes = 0;
        settings.Changed += () => changes++;
        Assert.True(settings.AddRomfsPath("D:/Game/romfs"));
        Assert.False(settings.AddRomfsPath("d:/game/romfs/"));
        Assert.False(settings.AddRomfsPath("  "));
        Assert.Equal(1, changes);
        Assert.True(settings.RemoveRomfsPath("D:\\Game\\romfs"));
        Assert.Empty(settings.RomfsPaths);
    }

    [Fact]
    public void ARomfsPathFromAnEarlierVersionBecomesADictionarySource()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "{\"RomfsPath\":\"D:/old\"}");
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(["D:/old"], loaded.RomfsPaths);
    }

    [Fact]
    public void AnOfferedFolderIsAskedOnceAndNotAgainAfterANoOrAnAdd()
    {
        StudioState state = new();
        state.RomfsOffer.Offer("D:/g");
        Assert.Equal("D:/g", state.RomfsOffer.Folder);
        state.RomfsOffer.Answer(false);
        state.RomfsOffer.Offer("D:/g");
        Assert.Null(state.RomfsOffer.Folder);
        state.RomfsOffer.Offer("D:/h");
        state.RomfsOffer.Answer(true);
        state.RomfsOffer.Offer("D:/h");
        Assert.Null(state.RomfsOffer.Folder);
        Assert.Equal(["D:/h"], state.Settings.RomfsPaths);
    }
}
