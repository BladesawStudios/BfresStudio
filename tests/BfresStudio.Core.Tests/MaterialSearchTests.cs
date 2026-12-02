namespace BfresStudio.Core.Tests;

public sealed class MaterialSearchTests
{
    private static MaterialCatalogue Sample()
    {
        MaterialKind skin = new("a", "arc", "Skin", new Dictionary<string, string>(), ["_p0", "_n0", "_u0", "_w0"], 2, new Dictionary<int, int> { [2] = 1, [4] = 1 });
        MaterialKind plain = new("b", "arc", "Standard", new Dictionary<string, string>(), ["_p0", "_n0", "_u0"], 5, new Dictionary<int, int> { [0] = 3, [1] = 2 });
        return new MaterialCatalogue([skin, plain], ["Model/Player_Link.bfres.zs", "Model/Rock_A.bfres.zs"],
        [
            new MaterialEntry(0, 0, "Mt_Face", "Mt_Face", 0),
            new MaterialEntry(1, 0, "Mt_Body", "Mt_Body", 1),
            new MaterialEntry(1, 1, "Mt_RockSurface", "Mt_RockSurface", 2),
        ],
        [["_a0"], ["_a0", "_n0", "_rgh0"], ["_a0", "_a1", "_n0", "_rah0"]]);
    }

    private static SamplerType Type(string name) => SamplerType.All.Single(t => t.Name == name);

    private static int[] Wanting(params (string Type, int Layers)[] wanted)
    {
        SamplerFilter filter = new();
        foreach (var (type, layers) in wanted) filter.Toggle(Type(type), layers);
        return [.. new MaterialSearch(Sample()).Run("", null, null, false, filter).Select(m => m.Entry).Order()];
    }

    [Fact]
    public void OnlyMaterialsWithEveryTraitAskedForAreListed()
    {
        MaterialCatalogue sample = Sample();
        MaterialCatalogue marked = sample with { Entries = [sample.Entries[0] with { Traits = MaterialTraits.Translucent }, sample.Entries[1] with { Traits = MaterialTraits.Translucent | MaterialTraits.Cutout }, sample.Entries[2]] };
        int[] Asking(MaterialTraits traits) => [.. new MaterialSearch(marked).Run("", null, null, false, null, traits).Select(m => m.Entry).Order()];
        Assert.Equal(MaterialTraits.Translucent | MaterialTraits.Cutout, marked.Present);
        Assert.Equal([0, 1, 2], Asking(MaterialTraits.None));
        Assert.Equal([0, 1], Asking(MaterialTraits.Translucent));
        Assert.Equal([1], Asking(MaterialTraits.Translucent | MaterialTraits.Cutout));
        Assert.Empty(Asking(MaterialTraits.Additive));
    }

    [Fact]
    public void OnlyMaterialsOfKindsWithEveryOptionAskedForAreListed()
    {
        MaterialCatalogue sample = Sample();
        MaterialKind set = sample.Kinds[1] with { Options = new Dictionary<string, string> { ["o_material_behave"] = "1", ["o_other"] = "5" } };
        MaterialCatalogue marked = sample with { Kinds = [sample.Kinds[0], set] };
        int[] Asking(params (string, string)[] held)
        {
            OptionFilter filter = new();
            foreach (var (name, value) in held) filter.Set(name, value);
            return [.. new MaterialSearch(marked).Run("", null, null, false, null, MaterialTraits.None, filter).Select(m => m.Entry).Order()];
        }

        Assert.Equal([0, 1, 2], Asking());
        Assert.Equal([1, 2], Asking(("o_material_behave", "1")));
        Assert.Equal([1, 2], Asking(("o_material_behave", "1"), ("o_other", "5")));
        Assert.Empty(Asking(("o_material_behave", "2")));
        Assert.Equal([1, 2], Asking(("o_material_behave", "2"), ("o_material_behave", "1")));
    }

    [Fact]
    public void OnlyMaterialsWithEveryTextureAskedForAreListed()
    {
        Assert.Equal([0, 1, 2], Wanting());
        Assert.Equal([1, 2], Wanting(("Normal", 1)));
        Assert.Equal([2], Wanting(("Normal", 1), ("Albedo", 2)));
        Assert.Equal([0], Wanting(("Normal", 0)));
        Assert.Empty(Wanting(("Normal", 2)));
    }

    [Fact]
    public void APackedTextureCountsForWhatIsPackedInIt()
    {
        Assert.Equal([1, 2], Wanting(("Roughness", 1)));
        Assert.Equal([2], Wanting(("Ambient occlusion", 1)));
        Assert.Equal([1], Wanting(("Roughness", 1), ("Packed RAH", 0)));
    }

    [Fact]
    public void TheZSamplerHoldsTransmission() => Assert.Equal(1, Type("Transmission").LayersIn(["_z0"]));

    [Fact]
    public void ALayerNamedTwiceIsCountedOnce()
    {
        Assert.Equal(1, Type("Roughness").LayersIn(["_rgh0", "rgh0", "_rah0"]));
        Assert.Equal(2, Type("Roughness").LayersIn(["_rgh0", "_rah1"]));
    }

    [Fact]
    public void AskingTwiceForTheSameThingLetsTheTypeGo()
    {
        SamplerFilter filter = new();
        filter.Toggle(Type("Normal"), 1);
        filter.Toggle(Type("Normal"), 2);
        Assert.Equal(2, filter.Wanted(Type("Normal")));
        filter.Toggle(Type("Normal"), 2);
        Assert.True(filter.IsEmpty);
        Assert.Null(filter.Wanted(Type("Normal")));
    }

    [Fact]
    public void ShaderWordsLookInTheMaterialsSamplers()
    {
        Assert.Equal([2], new MaterialSearch(Sample()).Run("#_rah", null, null, false).Select(m => m.Entry));
    }

    [Fact]
    public void WordsNarrowByMaterialAndModelName()
    {
        MaterialSearch search = new(Sample());
        Assert.Equal(3, search.Run("", null, null, false).Count);
        IReadOnlyList<MaterialMatch> face = search.Run("face", null, null, false);
        Assert.Equal(2, face.Count);
        Assert.Equal(0, face[0].Entry);
        Assert.Equal(2, search.Run("@link", null, null, false).Count);
        Assert.Single(search.Run("rock", null, null, false));
        Assert.Empty(search.Run("face body", null, null, false));
        Assert.Equal(["Player_Link", "Rock_A"], search.Models("").Select(m => m.Model));
    }

    [Fact]
    public void AMaterialNeedsASkinCountTheGameUsesItWith()
    {
        MaterialSearch search = new(Sample());
        IReadOnlyList<MaterialMatch> rigid = search.Run("", [0], null, false);
        Assert.Equal(3, rigid.Count);
        Assert.False(rigid[^1].Compatible);
        Assert.Equal(2, search.Run("", [0], null, true).Count);
        Assert.Equal([0], search.Run("", [3], null, true).Select(m => m.Entry));
        Assert.Empty(search.Run("", [6], null, true));
        Assert.Equal([0], search.Run("", [2, 3], null, true).Select(m => m.Entry));
        Assert.Empty(search.Run("", [1, 3], null, true));
    }

    [Fact]
    public void KnownOptionValuesAreNamedAndOthersAreNot()
    {
        Assert.Equal("1: all metal", OptionGlossary.Described("o_material_behave", "1"));
        Assert.Equal("7", OptionGlossary.Described("o_material_behave", "7"));
        Assert.Null(OptionGlossary.Of("o_other", "1"));
        Assert.Equal("eye", OptionGlossary.Of("o_special_material_behave", "8"));
        Assert.Equal("texture slot 3", OptionGlossary.Of("ns_metalness_select", "3"));
        Assert.Equal("colour parameter 0", OptionGlossary.Of("ns_albedo_select", "110"));
        Assert.Equal("none", OptionGlossary.Of("ns_ao_select", "300"));
        Assert.Equal("worked out by the shader", OptionGlossary.Of("ns_albedo_select", "1000"));
    }
}
