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
        saved.AddDictionarySource("D:/a");
        saved.AddDictionarySource("D:/b/");
        Assert.True(SettingsStore.Save(saved, File));
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(NavigationStyle.Unity, loaded.Navigation);
        Assert.Equal(1.5f, loaded.OrbitSensitivity);
        Assert.Equal(0.7f, loaded.ZoomSpeed);
        Assert.Equal(2.5f, loaded.FlySpeed);
        Assert.True(loaded.InvertZoom);
        Assert.Equal(["D:/a", "D:/b"], loaded.DictionarySources);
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
        Assert.True(settings.AddDictionarySource("D:/Game/romfs"));
        Assert.False(settings.AddDictionarySource("d:/game/romfs/"));
        Assert.False(settings.AddDictionarySource("  "));
        Assert.Equal(1, changes);
        Assert.True(settings.RemoveDictionarySource("D:\\Game\\romfs"));
        Assert.Empty(settings.DictionarySources);
    }

    [Fact]
    public void ARomfsPathFromAnEarlierVersionBecomesADictionarySource()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "{\"RomfsPath\":\"D:/old\"}");
        StudioSettings loaded = new();
        SettingsStore.Load(loaded, File);
        Assert.Equal(["D:/old"], loaded.DictionarySources);
    }

    [Fact]
    public void AnOfferedFolderIsAskedOnceAndNotAgainAfterANoOrAnAdd()
    {
        StudioState state = new();
        state.OfferDictionarySource("D:/g");
        Assert.Equal("D:/g", state.DictionaryOffer);
        state.AnswerDictionaryOffer(false);
        state.OfferDictionarySource("D:/g");
        Assert.Null(state.DictionaryOffer);
        state.OfferDictionarySource("D:/h");
        state.AnswerDictionaryOffer(true);
        state.OfferDictionarySource("D:/h");
        Assert.Null(state.DictionaryOffer);
        Assert.Equal(["D:/h"], state.Settings.DictionarySources);
    }
}
