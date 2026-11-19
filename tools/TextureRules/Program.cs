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
            rows.Add($"{Path.GetFileNameWithoutExtension(file)}\t{t.Width}\t{t.Height}\t{t.MipCount}\t{t.LayerCount}\t{t.FormatName}\t{r}{g}{b}{a}");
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
                    if (seen.TryAdd(t.Name, "")) rows.Add($"{t.Name}	{t.Width}	{t.Height}	{t.MipCount}	{t.ArrayLength}	{t.Format}	{string.Concat(t.ChannelTypes.Select(c => (int)c))}");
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
