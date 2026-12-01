using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class FaceOpeningsTests
{
    private static MaterialData Face() => new("Mt_Face", "", "uking_mat",
        [
            new("uking_transparency_color", "200"), new("uking_transparency_channel", "40"), new("uking_color0_calc_type", "17"),
            new("uking_color0_A", "4"), new("uking_color0_A_channel", "40"), new("uking_color0_B", "3"), new("uking_color0_B_channel", "40"), new("uking_color0_C", "4"), new("uking_color0_C_channel", "21"),
            new("uking_texcoord4_srt", "4"), new("uking_texcoord5_srt", "5"),
        ],
        [new("_a0", "Lash_Alb"), new("_a1", "Brow_Alb"), new("_a4", "Face_Alb")], 0, 0, AlphaClip: new AlphaClip("gequal", 0.5f),
        SamplerAssigns: [new("_e0", "_a0"), new("_t0", "_a1")], Params: [new("tex_srt5", new Vector4(2, 1, 0, 0))]);

    [Fact]
    public void AFaceIsCutByItsLashAndBrowTexturesOnTheLaterCoordinates()
    {
        FaceOpenings openings = Assert.IsType<FaceOpenings>(FaceOpenings.Of(Face()));

        Assert.Equal(("Lash_Alb", 2), (openings.Lash.Texture, openings.Lash.Uv));
        Assert.Equal(("Brow_Alb", 3), (openings.Brow.Texture, openings.Brow.Uv));
        Assert.NotEqual(Matrix3x2.Identity, openings.Lash.Transform);
        Assert.Equal(Matrix3x2.Identity, openings.Brow.Transform);
    }

    [Fact]
    public void ATearsOfTheKingdomFaceIsCutTheSameWay()
    {
        MaterialData face = Face() with
        {
            ShadingModel = "material",
            Options = [new("o_transparency_color", "200"), new("o_transparency_channel", "40"), new("o_texcoord4_mapping", "22"), new("o_texcoord5_mapping", "21"), new("o_texcoord5_srt", "5")],
            Params = [new("p_tex_srt5", new Vector4(2, 1, 0, 0))],
        };

        FaceOpenings openings = Assert.IsType<FaceOpenings>(FaceOpenings.Of(face));

        Assert.Equal(("Lash_Alb", "Brow_Alb"), (openings.Lash.Texture, openings.Brow.Texture));
        Assert.NotEqual(Matrix3x2.Identity, openings.Lash.Transform);
        Assert.Null(FaceOpenings.Of(face with { Options = [.. face.Options, new("o_color0_calc_type", "3")] }));
    }

    [Fact]
    public void AMaterialWithoutTheAlphaTestOrTheSumOrATextureHasNone()
    {
        Assert.Null(FaceOpenings.Of(Face() with { AlphaClip = null }));
        Assert.Null(FaceOpenings.Of(Face() with { Options = [new("uking_color0_calc_type", "17")] }));
        Assert.Null(FaceOpenings.Of(Face() with { Textures = [new("_a0", "Lash_Alb")] }));
    }
}
