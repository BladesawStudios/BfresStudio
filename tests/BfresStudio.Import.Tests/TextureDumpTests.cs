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

    // The format the rules choose for a texture, given its name, its size and what its picture is like, is the one the game gave it for this share of the game's textures (a floor a little under what was measured).
    [Theory]
    [InlineData("totk", TextureGame.Totk, 0.94)]
    [InlineData("botw", TextureGame.Botw, 0.935)]
    [InlineData("oot", TextureGame.Oot, 0.775)]
    public void TheFormatIsTheGamesOwnForMostTextures(string file, TextureGame game, double least)
    {
        string? folder = Environment.GetEnvironmentVariable("BFRESSTUDIO_TEXTURE_DUMPS");
        if (folder is null) return;
        int total = 0, right = 0;
        foreach (string line in File.ReadLines(Path.Combine(folder, file + ".tsv")))
        {
            string[] p = line.Split('	');
            if (p.Length < 16 || !int.TryParse(p[1], out int w) || !int.TryParse(p[2], out int h) || Family(p[5]) is not { } actual) continue;
            PictureTraits picture = new(p[7] == "1", p[8] == "1", p[9] == "1", int.Parse(p[10]), int.Parse(p[11]), int.Parse(p[12]), int.Parse(p[13]), int.Parse(p[14]), int.Parse(p[15]));
            total++;
            if (TextureRules.Choose(game, p[0], w, h, picture) == actual) right++;
        }

        Console.Error.WriteLine($"{file}: format is the game's on {right:N0} of {total:N0} ({(double)right / total:P1})");
        Assert.True((double)right / total >= least);
    }

    // "BC3 sRGB", "ASTC_8x5_SRGB", "BC5_SNORM" and the rest as a format of the rules.
    private static StoredFormat? Family(string format)
    {
        string f = format.Trim().ToUpperInvariant().Replace(' ', '_');
        bool srgb = f.EndsWith("_SRGB", StringComparison.Ordinal);
        foreach (string suffix in new[] { "_SRGB", "_UNORM", "_SNORM", "_UFLOAT", "_FLOAT", "_UINT" })
            if (f.EndsWith(suffix, StringComparison.Ordinal)) { f = f[..^suffix.Length]; break; }

        string? family = f switch
        {
            "R8G8B8A8" => "RGBA8", "R8G8" => "RG8", "R8" => "R8", "R16" => "R16", "R16_G16_B16_A16" => "RGBA16F", "BC6" => "BC6H", "R11_G11_B10" => "R11G11B10",
            _ when f.StartsWith("BC", StringComparison.Ordinal) || f.StartsWith("ASTC", StringComparison.Ordinal) => f,
            _ => null,
        };
        if (family is null) return null;
        if (family.StartsWith("ASTC", StringComparison.Ordinal)) family = family.Replace('X', 'x');
        if (format.Contains("SNORM", StringComparison.OrdinalIgnoreCase) && family.StartsWith("BC", StringComparison.Ordinal)) family += "S";
        return new StoredFormat(family, srgb);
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
