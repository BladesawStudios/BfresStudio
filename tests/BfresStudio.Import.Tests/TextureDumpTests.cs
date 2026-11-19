using BntxSharp;

namespace BfresStudio.Import.Tests;

// Runs the rules over every texture of the real games, as listed by `TextureRules <game> <romfs> <out.tsv>`; it runs only when BFRESSTUDIO_TEXTURE_DUMPS is a folder holding totk.tsv, botw.tsv and oot.tsv.
public sealed class TextureDumpTests
{
    private static IEnumerable<(string Name, int Width, int Height, int Mips, int Layers, string Format)> Rows(string folder, string game)
    {
        string path = Path.Combine(folder, game + ".tsv");
        if (!File.Exists(path)) yield break;
        foreach (string line in File.ReadLines(path))
        {
            string[] p = line.Split('\t');
            if (p.Length >= 7 && int.TryParse(p[1], out int w) && int.TryParse(p[2], out int h) && int.TryParse(p[3], out int m) && int.TryParse(p[4], out int l)) yield return (p[0], w, h, m, l, p[5]);
        }
    }

    [Theory]
    [InlineData("totk", TextureGame.Totk, 0.995)]
    [InlineData("botw", TextureGame.Botw, 0.995)]
    [InlineData("oot", TextureGame.Oot, 0.99)]
    public void TheNumberOfLevelsIsTheGamesOwn(string file, TextureGame game, double least)
    {
        string? folder = Environment.GetEnvironmentVariable("BFRESSTUDIO_TEXTURE_DUMPS");
        if (folder is null) return;
        int total = 0, right = 0;
        List<string> wrong = [];
        foreach (var row in Rows(folder, file).Where(r => r.Layers == 1 && Math.Max(r.Width, r.Height) <= TextureRules.MaxSide))
        {
            total++;
            TexturePlan plan = TextureRules.Plan(game, row.Name, row.Width, row.Height, new PictureTraits(false, false, false));
            // The format that decides one level is the game's own, so ask with it.
            int mips = TextureRules.MipCount(game, row.Name, TextureRules.Choose(game, row.Name, row.Width, row.Height), row.Width, row.Height);
            if (mips == row.Mips) right++;
            else if (wrong.Count < 6) wrong.Add($"{row.Name} {row.Width}x{row.Height} {row.Format}: game {row.Mips}, rules {mips}");
        }

        Console.Error.WriteLine($"{file}: levels right on {right:N0} of {total:N0} ({(double)right / total:P2}); e.g. {string.Join("; ", wrong)}");
        Assert.True((double)right / total >= least, string.Join("; ", wrong));
    }

    // Every kind of texture each game has can be planned, written as a BNTX (and for Tears of the Kingdom as a TXTG) with the levels the plan says, and read back.
    [Theory]
    [InlineData("totk", TextureGame.Totk)]
    [InlineData("botw", TextureGame.Botw)]
    [InlineData("oot", TextureGame.Oot)]
    public void EveryKindOfTextureOfTheGameCanBeMade(string file, TextureGame game)
    {
        string? folder = Environment.GetEnvironmentVariable("BFRESSTUDIO_TEXTURE_DUMPS");
        if (folder is null) return;
        PictureTraits[] traits = [new(false, false, false), new(true, false, false), new(false, true, false), new(false, false, true)];
        HashSet<string> done = [];
        int made = 0;
        foreach (var row in Rows(folder, file))
            foreach (PictureTraits t in traits)
            {
                TexturePlan plan = TextureRules.Plan(game, row.Name, 37, 23, t);
                if (!done.Add($"{plan.Target}|{plan.Swizzle}|{plan.Packing}|{plan.Mips}")) continue;
                Assert.True(TextureRules.IsMakeable(plan.Target.Family), $"{row.Name}: {plan.Target}");
                byte[] rgba = new byte[37 * 23 * 4];
                for (int i = 0; i < rgba.Length; i++) rgba[i] = (byte)(i * 7);
                BntxTexture texture = TextureBaker.Bake(row.Name, plan, rgba, 37, 23);
                Assert.Equal(plan.Mips, texture.MipCount);
                Assert.Equal(37 * 23 * 4, texture.ToRgba8().Length);
                if (game == TextureGame.Totk) Assert.NotEmpty(TextureExport.Txtg(plan, rgba, 37, 23));
                made++;
            }

        Console.Error.WriteLine($"{file}: {made} kinds of texture made");
        Assert.True(made > 5);
    }
}
