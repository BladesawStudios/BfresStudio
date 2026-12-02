using System.Runtime.InteropServices;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The interface's typeface: Inter, the face Blender's own interface uses, in one weight.</summary>
/// <remarks>
/// Inter (SIL OFL, licence embedded) falls back to ImGui's font if unreadable. <see cref="Load"/> runs in the controller's configure callback, before the atlas builds, and again when the scale or the
/// text size changes. It rasterises at the scale the screen is drawn at and draws at 1/scale, so text stays sharp.
/// </remarks>
public static class Fonts
{
    public const float BodySize = 14f;

    // Never freed: the atlas reads these bytes after Load returns, and every rebuild reads them again.
    private static IntPtr _data;
    private static int _length;

    public static ImFontPtr Body { get; private set; }

    public static unsafe void Load(float scale, float size = BodySize)
    {
        ImFontAtlasPtr atlas = ImGui.GetIO().Fonts;
        if (!Read())
        {
            Body = atlas.AddFontDefault();
            return;
        }

        ImFontConfigPtr config = ImGuiNative.ImFontConfig_ImFontConfig();
        config.FontDataOwnedByAtlas = false;
        config.OversampleH = 3;
        config.OversampleV = 2;
        Body = atlas.AddFontFromMemoryTTF(_data, _length, size * scale, config, atlas.GetGlyphRangesDefault());
        config.Destroy();
        ImGui.GetIO().FontGlobalScale = 1f / scale;
    }

    // Empties the atlas for Load to fill again.
    public static void Clear() => ImGui.GetIO().Fonts.Clear();

    private static bool Read()
    {
        if (_data != IntPtr.Zero) return true;
        using Stream? stream = typeof(Fonts).Assembly.GetManifestResourceStream("Inter-Regular.ttf");
        if (stream is null) return false;
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        _data = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, _data, bytes.Length);
        _length = bytes.Length;
        return true;
    }
}
