using System.Runtime.InteropServices;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The interface's typeface: Inter, the face Blender's own interface uses, in one weight.</summary>
/// <remarks>
/// Inter (SIL OFL, licence embedded) falls back to ImGui's font if unreadable. <see cref="Load"/> must run in the controller's configure callback, before the atlas builds. It rasterises at display
/// scale and draws at 1/scale, so text stays sharp.
/// </remarks>
public static class Fonts
{
    public const float BodySize = 14f;

    // Never freed: the atlas reads these bytes after Load returns.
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
