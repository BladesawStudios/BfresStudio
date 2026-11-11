using BntxSharp;

namespace BfresStudio.Import.Tests;

public sealed class TextureBakerTests
{
    // A smooth ramp: red across, green down, blue constant, alpha opaque.
    private static byte[] Ramp(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = (y * size + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(x * 255 / (size - 1)), (byte)(y * 255 / (size - 1)), 128, 255);
            }

        return rgba;
    }

    [Theory]
    [InlineData("Rock_A_Alb", TextureGame.Totk, "BC1")]
    [InlineData("Rock_A_Mtl", TextureGame.Totk, "BC4")]
    [InlineData("Npc_Hero_Nrm", TextureGame.Totk, "BC5")]
    [InlineData("Mt_Foo_Rgh", TextureGame.Oot, "BC4")]
    [InlineData("Mt_Foo_Nrm", TextureGame.Oot, "ASTC_5x5")]
    public void ABakedTextureIsInTheGamesFormatWithAFullMipChainAndReadsBack(string name, TextureGame game, string family)
    {
        byte[] rgba = Ramp(64);
        TexturePlan plan = TextureRules.Plan(game, name, 64, 64, new PictureTraits(false, false, false));
        Assert.Equal(family, plan.Target.Family);
        BntxTexture texture = TextureBaker.Bake(name, plan, rgba, 64, 64);
        Assert.Equal(7, texture.MipCount);
        Assert.Equal(64, texture.Width);
        byte[] top = texture.ToRgba8();
        Assert.Equal(64 * 64 * 4, top.Length);
        // The ramp is smooth, so a block format reads back close to what went in (the channel the format keeps).
        int middle = (32 * 64 + 32) * 4;
        if (plan.Packing == TexturePacking.Colour) Assert.InRange(top[middle], 112, 143);
        else Assert.InRange(top[middle], 100, 155);
    }

    [Fact]
    public void AnEditorAddsATextureToTheEmbeddedBntxAndUndoRestoresTheFile()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        byte[] rgba = Ramp(32);
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 32, 32, PictureTraitsReader.Measure(rgba, 32, 32));
        ModelDocument added = editor.Apply(document, new AddTexture("Mt_New_Alb", 32, 32, rgba, plan));
        Assert.Equal(document.Textures.Count + 1, added.Textures.Count);
        Assert.Contains(added.Textures, t => t.Name == "Mt_New_Alb" && t.Width == 32);
        ModelDocument reread = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Contains(reread.Textures, t => t.Name == "Mt_New_Alb");
        Assert.Throws<InvalidOperationException>(() => editor.Apply(added, new AddTexture("Mt_New_Alb", 32, 32, rgba, plan)));
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void TraitsTellAGreyMapAnAlphaPictureAndANormalMapApart()
    {
        byte[] grey = new byte[16 * 16 * 4], alpha = new byte[16 * 16 * 4], normal = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++)
        {
            (grey[i * 4], grey[i * 4 + 1], grey[i * 4 + 2], grey[i * 4 + 3]) = (90, 90, 90, 255);
            (alpha[i * 4], alpha[i * 4 + 1], alpha[i * 4 + 2], alpha[i * 4 + 3]) = (200, 30, 40, 100);
            (normal[i * 4], normal[i * 4 + 1], normal[i * 4 + 2], normal[i * 4 + 3]) = (128, 128, 255, 255);
        }

        Assert.True(PictureTraitsReader.Measure(grey, 16, 16).IsGrey);
        Assert.True(PictureTraitsReader.Measure(alpha, 16, 16).HasAlpha);
        Assert.True(PictureTraitsReader.Measure(normal, 16, 16).LooksLikeNormalMap);
        Assert.False(PictureTraitsReader.Measure(alpha, 16, 16).LooksLikeNormalMap);
    }
}
