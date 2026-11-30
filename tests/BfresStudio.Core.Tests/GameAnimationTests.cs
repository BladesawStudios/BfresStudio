using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class GameAnimationTests
{
    private static ModelDocument Fish()
    {
        BoneData root = new("root", -1, default, default, Vector3.One, default), spine = new("spine", 0, default, default, Vector3.One, default);
        return new ModelDocument("Animal_Bass.Bass.bfres.mc", "", "", [new ModelData("Bass", [], [], [root, spine])], []);
    }

    private static ActorEntry Actor(string name, string model, string file) => new(name, [new ActorModel("Animal_Bass", model)], [file]);

    private static AnimationEntry Entry(string path, params string[] bones) => AnimationEntry.Of(path, 0, 0, [("clip", 10, false, ClipKind.Skeletal, bones)]);

    [Fact]
    public void ActorsThatShowTheModelSpeakForIt()
    {
        ActorEntry[] actors = [Actor("Fish_B", "Boneless", "Other_Animation"), Actor("Fish_A", "Bass", "Animal_Bass_Animation")];
        GameAnimations game = GameAnimations.For(actors, Fish());
        Assert.Equal(["Fish_A"], game.Actors);
        Assert.Equal(["Animal_Bass", "Animal_Bass_Animation"], game.Files.Order());
    }

    [Fact]
    public void ActorsOfTheFileStandInWhereNoneShowsTheModel()
    {
        GameAnimations game = GameAnimations.For([Actor("Fish_B", "Boneless", "Other_Animation")], Fish());
        Assert.Equal(["Fish_B"], game.Actors);
        Assert.Contains("Other_Animation", game.Files);
    }

    [Fact]
    public void UsedListsTheGamesFilesWhereHalfTheBonesFit()
    {
        // The first is the game's and fits in part; the second fits wholly but no actor loads it; the third is the game's but made for something else.
        AnimationEntry[] entries =
        [
            Entry("Animal_Bass_Animation.anim.bfres.zs", "root", "spine", "chin"),
            Entry("Animal_Carp_Animation.anim.bfres.zs", "root", "spine"),
            Entry("Weapon_Bow_Animation.anim.bfres.zs", "root", "string", "limb"),
        ];
        ActorEntry[] actors = [Actor("Fish_A", "Bass", "Animal_Bass_Animation"), Actor("Fish_C", "Bass", "Weapon_Bow_Animation")];
        var found = AnimationSearch.Find(entries, Fish(), game: GameAnimations.For(actors, Fish()));
        Assert.Equal(["Animal_Bass_Animation.anim.bfres.zs"], found.Select(f => f.Entry.Path));
        var fitting = AnimationSearch.Find(entries, Fish(), scope: ClipScope.Fitting, game: GameAnimations.For(actors, Fish()));
        Assert.Equal(["Animal_Bass_Animation.anim.bfres.zs", "Animal_Carp_Animation.anim.bfres.zs"], fitting.Select(f => f.Entry.Path));
    }

    [Fact]
    public void AModelNoActorShowsKeepsTheFilesNamedForIt()
    {
        AnimationEntry[] entries = [Entry("Animal_Bass_Animation.anim.bfres.zs", "root"), Entry("Animal_Carp_Animation.anim.bfres.zs", "root")];
        var found = AnimationSearch.Find(entries, Fish(), game: GameAnimations.For([], Fish()));
        Assert.Equal(["Animal_Bass_Animation.anim.bfres.zs"], found.Select(f => f.Entry.Path));
    }
}
