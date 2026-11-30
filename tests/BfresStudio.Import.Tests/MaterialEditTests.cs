using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class MaterialEditTests
{
    private static ModelDocument Document()
    {
        ResFile file = BfresFile.Read(BfresImporterTests.TexturedQuad());
        Material material = MaterialSettingsTests.Material();
        material.Name = "mat";
        material.TextureRefs = [.. file.Models.Values[0].Materials.Values[0].TextureRefs];
        foreach (var sampler in file.Models.Values[0].Materials.Values[0].Samplers) material.Samplers.Add(sampler.Key, sampler.Value);
        file.Models.Values[0].Materials.RemoveAt(0);
        file.Models.Values[0].Materials.Add("mat", material);
        return BfresImporter.Read(BfresFile.Write(file), "q.bfres");
    }

    [Fact]
    public void ASettingIsSavedShownAndUndoneToTheSameBytes()
    {
        ModelDocument document = Document();
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        MaterialSetting colour = document.Models[0].Materials[0].Parameters!.Single(p => p.Name == "color");
        MaterialSetting wanted = colour with { Numbers = [0.125, .. colour.Numbers.Skip(1)] };
        ModelDocument changed = editor.Apply(document, new SetMaterialSetting(0, 0, false, wanted));
        Assert.Equal("Change Parameter", editor.UndoLabel);
        Assert.Equal(0.125f, changed.Models[0].Materials[0].Params!.Single(p => p.Key == "color").Value.X);
        // A renderer writes the new value into the model it has, so nothing is prepared again.
        Assert.True(PreparedCoverage.Of(document).Covers(PreparedCoverage.Of(changed)));
        Assert.NotEmpty(ParameterChanges.Between(document.Models[0].Materials, changed.Models[0].Materials));
        ModelDocument reread = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Equal(0.125, reread.Models[0].Materials[0].Parameters!.Single(p => p.Name == "color").Numbers[0]);
        byte[] after = editor.Write();
        editor.Undo();
        Assert.Equal(before, editor.Write());
        editor.Redo();
        Assert.Equal(after, editor.Write());
    }

    [Fact]
    public void ShaderSettingsChangeTogetherAndTheRenderStateFollows()
    {
        ModelDocument document = Document();
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument changed = editor.Apply(document, new SetShaderSettings(0, 0, [new SettingChange("gsys_render_state_mode", true, "mask"), new SettingChange("o_fog", false, "True")]));
        MaterialData material = changed.Models[0].Materials[0];
        Assert.Equal(["mask"], material.RenderInfos!.Single(r => r.Name == "gsys_render_state_mode").Words);
        Assert.Equal("True", material.Options.Single(o => o.Key == "o_fog").Value);
        Assert.Equal("True", BfresImporter.Read(editor.Write(), "q.bfres").Models[0].Materials[0].Options.Single(o => o.Key == "o_fog").Value);
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ARefusedChangeLeavesTheFileAsItWas()
    {
        ModelDocument document = Document();
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetShaderSettings(0, 0, [new SettingChange("o_fog", false, "True"), new SettingChange("o_missing", false, "1")])));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetShaderSettings(0, 0, [])));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetShaderSettings(0, 4, [new SettingChange("o_fog", false, "True")])));
        Assert.Equal(before, editor.Write());
        Assert.False(editor.Dirty);
    }
}
