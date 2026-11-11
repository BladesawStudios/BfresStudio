using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The interface's typefaces: one plain system sans, and its bold for headings.</summary>
/// <remarks>
/// Verdana on Windows, which is the closest system face to the DejaVu Sans that Blender's interface long used: wide, open and clear at small sizes, with no stylistic flourish. DejaVu Sans
/// elsewhere; nothing is bundled. When neither exists the atlas falls back to ImGui's own face, so the interface is only plainer, not broken. <see cref="Load"/> must run inside the
/// controller's configure callback, before the atlas is built. Faces are rasterised at the display scale and drawn back at 1/scale by <c>FontGlobalScale</c>, so text stays sharp on a scaled
/// display while every other size stays in logical pixels.
/// </remarks>
public static class Fonts
{
    public const float BodySize = 13f;

    public static ImFontPtr Body { get; private set; }

    public static ImFontPtr Strong { get; private set; }

    public static void Load(float scale)
    {
        ImFontAtlasPtr atlas = ImGui.GetIO().Fonts;
        (string? regular, string? strong) = Faces();
        if (regular is null)
        {
            Body = Strong = atlas.AddFontDefault();
            return;
        }

        Body = Add(atlas, regular, BodySize * scale);
        Strong = strong is null ? Body : Add(atlas, strong, BodySize * scale);
        ImGui.GetIO().FontGlobalScale = 1f / scale;
    }

    private static unsafe ImFontPtr Add(ImFontAtlasPtr atlas, string path, float size)
    {
        ImFontConfigPtr config = ImGuiNative.ImFontConfig_ImFontConfig();
        config.OversampleH = 1;
        config.OversampleV = 1;
        config.PixelSnapH = true;
        ImFontPtr font = atlas.AddFontFromFileTTF(path, size, config, atlas.GetGlyphRangesDefault());
        config.Destroy();
        return font;
    }

    private static (string? Regular, string? Strong) Faces()
    {
        if (OperatingSystem.IsWindows())
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            return (Existing(dir, "verdana.ttf", "segoeui.ttf"), Existing(dir, "verdanab.ttf", "segoeuib.ttf"));
        }

        string[] dirs = ["/usr/share/fonts/truetype/dejavu", "/usr/share/fonts/dejavu", "/usr/share/fonts/TTF"];
        string? found = dirs.FirstOrDefault(Directory.Exists);
        return found is null ? (null, null) : (Existing(found, "DejaVuSans.ttf"), Existing(found, "DejaVuSans-Bold.ttf"));
    }

    private static string? Existing(string dir, params string[] names) => names.Select(n => Path.Combine(dir, n)).FirstOrDefault(File.Exists);
}
