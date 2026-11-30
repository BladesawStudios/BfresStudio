namespace BfresStudio.Core.Tests;

public sealed class ParameterChangesTests
{
    private static MaterialData Material(string name, params MaterialSetting[] parameters) => new(name, "", "", [], [], parameters.Length, 0, Parameters: parameters);

    private static MaterialSetting Floats(string name, params double[] numbers) => new(name, MaterialSettingKind.Float, numbers, []);

    [Fact]
    public void OnlyTheValuesThatDifferAreWritten()
    {
        MaterialData before = Material("mat", Floats("colour", 1, 1, 1), Floats("rough", 0.5)), now = Material("mat", Floats("colour", 1, 0.25, 1), Floats("rough", 0.5));
        NamedWrite write = Assert.Single(ParameterChanges.Between([before], [now]));
        Assert.Equal(new NamedWrite("mat", "colour", 4, BitConverter.SingleToUInt32Bits(0.25f)), write);
    }

    [Fact]
    public void WholeNumbersOfATextureMatrixAreWrittenWhole()
    {
        MaterialSetting before = new("srt", MaterialSettingKind.TextureMatrix, [0, 1, 1, 0, 0, 0], []), now = before with { Numbers = [2, 1, 1, 0, 0.5, 0] };
        Assert.Equal([new NamedWrite("mat", "srt", 0, 2), new NamedWrite("mat", "srt", 16, BitConverter.SingleToUInt32Bits(0.5f))],
            ParameterChanges.Between([Material("mat", before)], [Material("mat", now)]));
    }

    [Fact]
    public void WhatThePreparedModelDoesNotHaveIsLeftOut()
    {
        MaterialData before = Material("mat", Floats("colour", 1, 1)), renamed = Material("other", Floats("colour", 0, 0)), grown = Material("mat", Floats("colour", 0, 0, 0), Floats("new", 1));
        Assert.Empty(ParameterChanges.Between([before], [renamed, grown]));
    }
}
