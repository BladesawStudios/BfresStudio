using System.Runtime.InteropServices;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The interface's typeface: Inter, the face Blender's own interface uses, in one weight.</summary>
/// <remarks>
/// Inter is embedded in the assembly (SIL Open Font License; the licence text is embedded beside it). Hierarchy comes from colour and spacing rather than a bold weight, as in Blender. When the
/// face cannot be read the atlas falls back to ImGui's own, so the interface is plainer, not broken. <see cref="Load"/> must run inside the controller's configure callback, before the atlas
/// is built. The face is rasterised at the display scale and drawn back at 1/scale by <c>FontGlobalScale</c>, so text stays sharp on a scaled display while every other size stays in logical pixels.
/// </remarks>
public static class Fonts
{
    public const float BodySize = 14f;

    // The atlas reads the font data when it is built, after Load returns, so the bytes stay allocated for the life of the process.
    private static IntPtr _data;

    public static ImFontPtr Body { get; private set; }

    public static unsafe void Load(float scale)
    {
        ImFontAtlasPtr atlas = ImGui.GetIO().Fonts;
        using Stream? stream = typeof(Fonts).Assembly.GetManifestResourceStream("Inter-Regular.ttf");
        if (stream is null)
        {
            Body = atlas.AddFontDefault();
            return;
        }

        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        _data = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, _data, bytes.Length);
        ImFontConfigPtr config = ImGuiNative.ImFontConfig_ImFontConfig();
        config.FontDataOwnedByAtlas = false;
        config.OversampleH = 3;
        config.OversampleV = 2;
        Body = atlas.AddFontFromMemoryTTF(_data, bytes.Length, BodySize * scale, config, atlas.GetGlyphRangesDefault());
        config.Destroy();
        ImGui.GetIO().FontGlobalScale = 1f / scale;
    }
}
