using System.Collections.Concurrent;
using BntxSharp;
using TxtgSharp;
using TextureRules;
using ZsDicSharp;

// Dumps one line per texture of a game's romfs: name, size, mip count, format, colour space and channel selectors.
// usage: TextureRules totk|oot <romfs> <out.tsv>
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
            rows.Add($"{Path.GetFileNameWithoutExtension(file)}\t{t.Width}\t{t.Height}\t{t.MipCount}\t{t.LayerCount}\t{t.FormatName}\t{r}{g}{b}{a}");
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
                rows.Add($"{t.Name}\t{t.Width}\t{t.Height}\t{t.MipCount}\t{t.ArrayLength}\t{t.Format}\t{string.Concat(t.ChannelTypes.Select(c => (int)c))}");
        }
        catch (Exception) { Interlocked.Increment(ref failed); }
    });
}

File.WriteAllLines(output, rows.OrderBy(r => r, StringComparer.Ordinal));
Console.WriteLine($"{rows.Count} textures, {failed} files failed");
