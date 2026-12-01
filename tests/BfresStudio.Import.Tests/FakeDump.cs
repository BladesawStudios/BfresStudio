namespace BfresStudio.Import.Tests;

// The file that marks a made-up folder as a whole game dump rather than a mod.
internal static class FakeDump
{
    public static void Mark(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "System"));
        File.WriteAllBytes(Path.Combine(root, "System", "RegionLangMask.txt"), [0]);
    }
}
