namespace BfresStudio.Core.Tests;

public sealed class MaterialListingTests
{
    private static MaterialCatalogue Sample()
    {
        MaterialKind skinned = new("a", "arc", "Skin", new Dictionary<string, string>(), ["_p0"], 1, new Dictionary<int, int> { [4] = 1 });
        MaterialKind rigid = new("b", "arc", "Standard", new Dictionary<string, string>(), ["_p0"], 1, new Dictionary<int, int> { [0] = 1 });
        return new MaterialCatalogue([skinned, rigid], ["Model/Link.bfres.zs", "Model/Rock.bfres.zs"],
            [new MaterialEntry(0, 0, "Mt_Face", "Mt_Face", 0), new MaterialEntry(1, 1, "Mt_Rock", "Mt_Rock", 0)], [["_a0"]]);
    }

    private static MaterialListing Listed(MaterialCatalogue catalogue)
    {
        MaterialListing listing = new();
        listing.Read(catalogue);
        listing.Refresh(null, null);
        return listing;
    }

    private static int[] Entries(MaterialListing listing) => [.. listing.Matches.Select(m => m.Entry).Order()];

    [Fact]
    public void OnlyAnotherCatalogueIsTakenUpAfresh()
    {
        MaterialCatalogue catalogue = Sample();
        MaterialListing listing = Listed(catalogue);
        listing.Picked = 1;
        Assert.False(listing.Read(catalogue));
        Assert.Equal(1, listing.Picked);
        Assert.True(listing.Read(Sample()));
        Assert.Equal(-1, listing.Picked);
    }

    [Fact]
    public void NarrowingToAModelKeepsTheCountsOfTheOthers()
    {
        MaterialListing listing = Listed(Sample());
        listing.Picked = 0;
        listing.Model = "Rock";
        listing.Refresh(null, null);
        Assert.Equal([1], Entries(listing));
        Assert.Equal([("Link", 1), ("Rock", 1)], listing.Models);
        Assert.Equal(-1, listing.Picked);
    }

    [Fact]
    public void APickTheObjectsCannotTakeStaysPicked()
    {
        MaterialListing listing = Listed(Sample());
        listing.Picked = 0;
        listing.Refresh([0], null);
        Assert.Equal([1], Entries(listing));
        Assert.Equal(0, listing.Picked);
    }

    [Fact]
    public void ResettingKeepsWhatIsTyped()
    {
        MaterialListing listing = Listed(Sample());
        (listing.Filter, listing.Model, listing.OnlyCompatible, listing.Picked) = ("rock", "Rock", false, 1);
        listing.Reset();
        Assert.Equal(("rock", null, true, -1), (listing.Filter, listing.Model, listing.OnlyCompatible, listing.Picked));
    }
}
