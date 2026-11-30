using AampSharp;
using BymlSharp;
using SarcSharp;

namespace BfresStudio.Import.Tests;

public sealed class ActorReaderTests
{
    private static void Add(SarcFile pack, string path, string yaml) => pack.Set(path, Byml.FromYaml(yaml).ToBinary());

    private static ParameterObject Object(ParameterList list, string name, params (string Name, string Value)[] values)
    {
        ParameterObject made = new();
        foreach (var (key, value) in values) made.Set(key, Parameter.FromString(ParameterType.String64, value));
        list.Objects.Add(new(Crc32.Hash(name), made));
        return made;
    }

    private static ParameterList List(ParameterList list, string name)
    {
        ParameterList made = new();
        list.Lists.Add(new(Crc32.Hash(name), made));
        return made;
    }

    [Fact]
    public void ASwitchActorNamesWhatItsComponentsAndTheirParentsName()
    {
        SarcFile pack = new();
        Add(pack, "Actor/Fish.engine__actor__ActorParam.bgyml", """
            $parent: Work/Actor/Base.engine__actor__ActorParam.gyml
            Components:
              ModelInfoRef: "?Component/ModelInfo/Fish.engine__component__ModelInfo.bgyml"
            """);
        Add(pack, "Actor/Base.engine__actor__ActorParam.bgyml", """
            Components:
              ModelInfoRef: "?Component/ModelInfo/Base.engine__component__ModelInfo.bgyml"
              AnimationRef: "?Component/AnimationParam/Fish.engine__component__AnimationParam.bgyml"
            """);
        Add(pack, "Component/ModelInfo/Fish.engine__component__ModelInfo.bgyml", """
            $parent: Work/Component/ModelInfo/Base.engine__component__ModelInfo.gyml
            FmdbName: Bass
            """);
        Add(pack, "Component/ModelInfo/Base.engine__component__ModelInfo.bgyml", """
            ModelProjectName: Animal_Bass
            FmdbName: Plain
            """);
        Add(pack, "Component/AnimationParam/Fish.engine__component__AnimationParam.bgyml", """
            AnimationResources:
              - ModelProjectName: Animal_Bass_Animation
            """);

        ActorEntry actor = SwitchActorReader.Read("Fish", pack)!;
        Assert.Equal([new ActorModel("Animal_Bass", "Bass")], actor.Models);
        Assert.Equal(["Animal_Bass_Animation"], actor.Animations);
    }

    [Fact]
    public void ABotwActorNamesTheUnitsOfItsModelListAndTheFilesItsSequencesAdd()
    {
        ParameterIO link = new(), models = new(), sequences = new();
        Object(link.Root, "LinkTarget", ("ModelUser", "Fish"), ("ASUser", "Fish"));
        ParameterList model = List(List(models.Root, "ModelData"), "ModelData_0");
        Object(model, "Base", ("Folder", "Animal_Bass"));
        Object(List(model, "Unit"), "Unit_0", ("UnitName", "Bass"));
        Object(List(sequences.Root, "AddReses"), "AddRes_0", ("Anim", "Animal_Bass_Animation"));
        SarcFile pack = new();
        pack.Set("Actor/ActorLink/Fish.bxml", link.ToBinary());
        pack.Set("Actor/ModelList/Fish.bmodellist", models.ToBinary());
        pack.Set("Actor/ASList/Fish.baslist", sequences.ToBinary());

        ActorEntry actor = BotwActorReader.Read("Fish", pack)!;
        Assert.Equal([new ActorModel("Animal_Bass", "Bass")], actor.Models);
        Assert.Equal(["Animal_Bass_Animation"], actor.Animations);
    }

    [Fact]
    public void AnActorThatShowsNoModelIsNotListed() => Assert.Null(SwitchActorReader.Read("Nothing", new SarcFile()));
}
