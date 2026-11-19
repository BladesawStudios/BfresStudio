using System.Collections.Concurrent;
using BntxSharp;
using TxtgSharp;
using TextureRules;
using ZsDicSharp;

// Dumps one line per texture of a game's romfs: name, size, mip count, format, colour space and channel selectors.
// usage: TextureRules totk|botw|oot <romfs> <out.tsv>
if (args[0] == "learn")
{
    LearnCommand.Run(args[1..]);
    return;
}

string game = args[0], romfs = args[1], output = args[2];
ConcurrentBag<string> rows = [];
int failed = 0;
if (game == "totk")
{
    string[] files = Directory.GetFiles(Path.Combine(romfs, "TexToGo"), "*.txtg", SearchOption.AllDirectories);
    Parallel.ForEach(files, file =>
    {
        try
        {
            TxtgFile t = TxtgFile.FromFile(file);
            (byte r, byte g, byte b, byte a) = t.ChannelSelectors;
            rows.Add($"{Path.GetFileNameWithoutExtension(file)}\t{t.Width}\t{t.Height}\t{t.MipCount}\t{t.LayerCount}\t{t.FormatName}\t{r}{g}{b}{a}\t{Features(t.Width, t.Height, t.MipCount, level => t.Render(0, level))}");
        }
        catch (Exception) { Interlocked.Increment(ref failed); }
    });
}
else if (game == "botw")
{
    // A Breath of the Wild model keeps its textures as BNTX files inside its Tex.sbfres, Tex1.sbfres and so on (Yaz0), each name once however many models share it.
    string[] files = Directory.GetFiles(Path.Combine(romfs, "Model"), "*.Tex*.sbfres");
    ConcurrentDictionary<string, string> seen = new();
    Parallel.ForEach(files, file =>
    {
        try
        {
            byte[] data = File.ReadAllBytes(file);
            if (Yaz0Sharp.Yaz0.IsCompressed(data)) data = Yaz0Sharp.Yaz0.Decompress(data);
            foreach (var external in BfresSharp.BfresFile.Read(data).ExternalFiles.Where(e => BntxFile.IsBntx(e.Value.Data.Span)))
                foreach (BntxTexture t in BntxFile.Load(external.Value.Data.ToArray()).Textures)
                    if (seen.TryAdd(t.Name, "")) rows.Add($"{t.Name}	{t.Width}	{t.Height}	{t.MipCount}	{t.ArrayLength}	{t.Format}	{string.Concat(t.ChannelTypes.Select(c => (int)c))}	{Features(t.Width, t.Height, t.MipCount, level => t.Render(level))}");
        }
        catch (Exception) { Interlocked.Increment(ref failed); }
    });
}
else
{
    ZsDic dic = ZsDic.FromRomfs(romfs);
    string[] files = Directory.GetFiles(Path.Combine(romfs, "Tex"), "*.bntx.zs", SearchOption.AllDirectories);
    Parallel.ForEach(files, file =>
    {
        try
        {
            BntxFile bntx = BntxFile.Load(dic.DecompressFile(file));
            foreach (BntxTexture t in bntx.Textures)
                rows.Add($"{t.Name}\t{t.Width}\t{t.Height}\t{t.MipCount}\t{t.ArrayLength}\t{t.Format}\t{string.Concat(t.ChannelTypes.Select(c => (int)c))}\t{Features(t.Width, t.Height, t.MipCount, level => t.Render(level))}");
        }
        catch (Exception) { Interlocked.Increment(ref failed); }
    });
}

File.WriteAllLines(output, rows.OrderBy(r => r, StringComparer.Ordinal));
Console.WriteLine($"{rows.Count} textures, {failed} files failed");
return;

// What the picture is like, measured as the studio measures a picture it is given: on the smallest mip level whose sides are not larger than 128 (the whole texture when it is smaller), so that the learnt rules can be asked the
// same question of a new picture. Tab separated: alpha, grey, normal, detail, contrast, colour; empty when the level cannot be decoded.
static string Features(int width, int height, int mips, Func<int, byte[]> decode)
{
    try
    {
        int level = 0;
        while (level + 1 < mips && Math.Max(width >> level, height >> level) > BfresStudio.PictureTraitsReader.Side) level++;
        int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
        BfresStudio.PictureTraits t = BfresStudio.PictureTraitsReader.Measure(decode(level), w, h);
        return $"{(t.HasAlpha ? 1 : 0)}	{(t.IsGrey ? 1 : 0)}	{(t.LooksLikeNormalMap ? 1 : 0)}	{t.Detail}	{t.Contrast}	{t.Colour}	{t.Clear}	{t.Coarse}	{t.Flat}";
    }
    catch (Exception) { return ""; }
}
