namespace BfresStudio.Core.Tests;

public class ShadedSettingsTests
{
    [Fact]
    public void TheSunStartsStrongerThanTheGamesOwnLevel()
    {
        Assert.True(new ShadedSettings().SunStrength > 1f);
    }

    [Fact]
    public void ValuesAreClampedToTheRangeOfTheirSliders()
    {
        ShadedSettings look = new() { SunStrength = 99f, Wetness = -3f, Exposure = 0f };
        Assert.Equal(8f, look.SunStrength);
        Assert.Equal(0f, look.Wetness);
        Assert.Equal(0.02f, look.Exposure);
    }

    [Fact]
    public void OnlyARealChangeRaisesTheEventAndBumpsTheVersion()
    {
        ShadedSettings look = new();
        int raised = 0;
        look.Changed += () => raised++;
        look.Occlusion = look.Occlusion;
        Assert.Equal(0, look.Version);
        look.Occlusion = 0.5f;
        Assert.Equal(1, look.Version);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ResetReturnsEveryControlToItsDefault()
    {
        ShadedSettings look = new() { SunStrength = 1f, KeyLight = 2f, Wetness = 1f, FogDensity = 3f, Subsurface = 0f };
        look.Reset();
        Assert.Equal(ShadedSettings.DefaultSunStrength, look.SunStrength);
        Assert.Equal(ShadedSettings.DefaultKeyLight, look.KeyLight);
        Assert.Equal(0f, look.Wetness);
        Assert.Equal(ShadedSettings.DefaultFogDensity, look.FogDensity);
        Assert.Equal(ShadedSettings.DefaultSubsurface, look.Subsurface);
    }

    [Fact]
    public void ExposureStartsAt034AndTheSunAngleStaysInRange()
    {
        ShadedSettings look = new() { SunAzimuth = 400f, SunElevation = -5f };
        Assert.Equal(0.34f, ShadedSettings.DefaultExposure);
        Assert.Equal(180f, look.SunAzimuth);
        Assert.Equal(0f, look.SunElevation);
    }

    [Fact]
    public void TheFastPreviewIsOffUntilTheUserTurnsItOn()
    {
        Assert.False(new StudioSettings().FastShadedPreview);
    }

    [Fact]
    public void SupersamplingAndFieldHazeAreOffUntilTheUserTurnsThemOn()
    {
        Assert.False(new StudioSettings().Supersampling);
        Assert.False(new StudioSettings().FieldHaze);
    }

    [Fact]
    public void SupersamplingAndFieldHazeAreSaved()
    {
        string path = Path.Combine(Path.GetTempPath(), $"bfresstudio-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(SettingsStore.Save(new StudioSettings { Supersampling = true, FieldHaze = true }, path));
            StudioSettings loaded = new();
            SettingsStore.Load(loaded, path);
            Assert.True(loaded.Supersampling);
            Assert.True(loaded.FieldHaze);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
