using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Every colour, size and spacing of the interface, and the ImGui style built from them.</summary>
/// <remarks>
/// The look is Blender's dark theme taken darker: a near-black gap between flat areas, area headers a step lighter than their bodies, flat inputs and one blue accent. Panels
/// read their colours from here and never hard-code one. <see cref="Apply"/> runs once after the font atlas is built.
/// </remarks>
public static class Theme
{
    public static readonly Vector4 Gap = Hex(0x141414), Area = Hex(0x232323), Header = Hex(0x2b2b2b), Section = Hex(0x303030), SectionBody = Hex(0x282828);
    public static readonly Vector4 TabIdle = Hex(0x1b1b1b), TabIdleHover = Hex(0x262626), TabBody = Hex(0x2b2b2b);
    public static readonly Vector4 Field = Hex(0x1b1b1b), FieldHover = Hex(0x2e2e2e), Button = Hex(0x393939), ButtonHover = Hex(0x484848), ButtonActive = Hex(0x555555);
    public static readonly Vector4 Accent = Hex(0x4772b3), AccentHover = Hex(0x5580c4), AccentActive = Hex(0x3a62a0);
    public static readonly Vector4 Text = Hex(0xd4d4d4), TextDim = Hex(0x8c8c8c), TextBright = Hex(0xf2f2f2), Outline = Hex(0x0f0f0f), Separator = Hex(0x1a1a1a);
    public static readonly Vector4 Good = Hex(0x8fcf9a), Bad = Hex(0xe58b8b), Warn = Hex(0xffcc66), KeyMark = Hex(0xd8a64a);
    public static readonly Vector4 RowHover = Hex(0x333333), RowStripe = Hex(0x272727), SectionHover = Hex(0x383838), TileHover = Hex(0x6a6a6a), GuideLine = Hex(0x303030), PictureBack = Hex(0x1b1b1b);
    // The outliner's rows by kind.
    public static readonly Vector4 ModelTint = Hex(0x9bb7e0), GroupTint = Hex(0xb8b8b8), MeshTint = Hex(0xe0a96a), BoneTint = Hex(0x8fcf9a);
    public static readonly Vector4 CloseHover = Hex(0xe81123), ClosePressed = Hex(0xb00f1c);
    // Over the viewport.
    public static readonly Vector4 AxisX = Hex(0xd9485f), AxisY = Hex(0x8fc247), AxisZ = Hex(0x4a8bdc), GizmoHover = new(1, 1, 1, 0.06f), GizmoLabel = new(0.08f, 0.08f, 0.08f, 1f), TextBacking = new(0, 0, 0, 0.55f);
    // Packed ABGR, as the draw list takes them.
    public const uint CardShadow = 0x66000000, FadedPicture = 0x55FFFFFF;

    public const float AreaRounding = 7f, WidgetRounding = 4f, ListRounding = 1f, GapSize = 3f;
    public const float HeaderHeight = 30f, StatusHeight = 24f, TopBarHeight = 30f, RowHeight = 22f, LabelWidth = 118f;

    // Shared by every dialog window.
    public static readonly Vector4 DialogBorder = Hex(0x3f3f3f);
    public static readonly Vector2 DialogPadding = new(16, 14), DialogTitlePadding = new(12, 7), DialogMinimum = new(360, 160);
    public const float DialogMargin = 32f, DialogShortest = 60f, DialogLabelWidth = 112f;

    // Dialog sizes (height 0 fits content) and minimums, room under lists, and buttons.
    public static readonly Vector2 QuestionDialog = new(460, 0), OfferDialog = new(520, 0), UpdateDialog = new(640, 0), UpdateMinimum = new(480, 200);
    public static readonly Vector2 ExportDialog = new(620, 640), ExportSummary = new(620, 0), ExportMinimum = new(480, 320), ImportDialog = new(880, 520), ImportMinimum = new(640, 320);
    public static readonly Vector2 DialogButton = new(110, 0), DialogWideButton = new(210, 0), DialogGap = new(0, 6);
    public const float DialogFooter = 76f, DialogButtonRow = 32f, NotesHeight = 320f, TooltipWidth = 360f;

    public static readonly Vector2 PreferencesDialog = new(760, 440), PreferencesMinimum = new(560, 280), PagePadding = new(8, 8);
    public const float SidebarWidth = 150f, SidebarRowHeight = 26f, BindingColumn = 188f, SmallButton = 22f;

    public static readonly Vector2 PickerDialog = new(1240, 720), PickerMinimum = new(900, 480), PickerPadding = new(14, 12);

    public static readonly Vector2 ModelImportDialog = new(1280, 820), ModelImportMinimum = new(960, 560);
    public const float ImportSidebar = 320f, ImportLabelWidth = 80f, ImportFooter = 48f;
    public const float PreviewHeight = 160f, PreviewSpacing = 8f, ComboWidth = 260f, ShortFieldWidth = 170f, NumberWidth = 110f;

    public const float MeshTrianglesWidth = 70f, MeshMaterialWidth = 240f, MeshMaterialLeast = 120f, MeshStatusWidth = 220f, MeshStatusLeast = 140f, MeshColumnGap = 12f, Swatch = 14f, ChannelPickerWidth = 70f;

    public const float ToastWidth = 460f, ToastMargin = 12f;

    public static Vector4 Hex(int rgb, float alpha = 1f) => new(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, alpha);

    // Distinct from its neighbours' colours.
    public static Vector3 Distinct(int place)
    {
        float hue = place * 0.618034f % 1f;
        float r = MathF.Abs(hue * 6f - 3f) - 1f, g = 2f - MathF.Abs(hue * 6f - 2f), b = 2f - MathF.Abs(hue * 6f - 4f);
        Vector3 rgb = new(Math.Clamp(r, 0f, 1f), Math.Clamp(g, 0f, 1f), Math.Clamp(b, 0f, 1f));
        return ((rgb - Vector3.One) * 0.55f + Vector3.One) * 0.95f;
    }

    public static void Apply()
    {
        ImGuiStylePtr s = ImGui.GetStyle();
        s.WindowPadding = new Vector2(0, 0);
        s.FramePadding = new Vector2(8, 4);
        s.ItemSpacing = new Vector2(6, 5);
        s.ItemInnerSpacing = new Vector2(6, 4);
        s.IndentSpacing = 14;
        s.ScrollbarSize = 10;
        s.GrabMinSize = 10;
        s.WindowBorderSize = 0;
        s.ChildBorderSize = 0;
        s.PopupBorderSize = 1;
        s.FrameBorderSize = 1;
        s.WindowRounding = AreaRounding;
        s.ChildRounding = WidgetRounding;
        s.FrameRounding = WidgetRounding;
        s.PopupRounding = 6;
        s.ScrollbarRounding = 6;
        s.GrabRounding = WidgetRounding;
        s.TabRounding = WidgetRounding;
        s.ButtonTextAlign = new Vector2(0.5f, 0.5f);
        s.WindowMenuButtonPosition = ImGuiDir.None;

        Vector4[] c = new Vector4[(int)ImGuiCol.COUNT];
        c[(int)ImGuiCol.Text] = Text;
        c[(int)ImGuiCol.TextDisabled] = TextDim;
        c[(int)ImGuiCol.WindowBg] = Area;
        c[(int)ImGuiCol.ChildBg] = Vector4.Zero;
        c[(int)ImGuiCol.PopupBg] = Hex(0x1e1e1e, 0.98f);
        c[(int)ImGuiCol.Border] = Outline;
        c[(int)ImGuiCol.BorderShadow] = Vector4.Zero;
        c[(int)ImGuiCol.FrameBg] = Field;
        c[(int)ImGuiCol.FrameBgHovered] = FieldHover;
        c[(int)ImGuiCol.FrameBgActive] = FieldHover;
        c[(int)ImGuiCol.TitleBg] = Header;
        c[(int)ImGuiCol.TitleBgActive] = Header;
        c[(int)ImGuiCol.TitleBgCollapsed] = Header;
        c[(int)ImGuiCol.MenuBarBg] = Header;
        c[(int)ImGuiCol.ScrollbarBg] = Vector4.Zero;
        c[(int)ImGuiCol.ScrollbarGrab] = Hex(0x3f3f3f);
        c[(int)ImGuiCol.ScrollbarGrabHovered] = Hex(0x505050);
        c[(int)ImGuiCol.ScrollbarGrabActive] = Hex(0x606060);
        c[(int)ImGuiCol.CheckMark] = TextBright;
        c[(int)ImGuiCol.SliderGrab] = Accent;
        c[(int)ImGuiCol.SliderGrabActive] = AccentHover;
        c[(int)ImGuiCol.Button] = Button;
        c[(int)ImGuiCol.ButtonHovered] = ButtonHover;
        c[(int)ImGuiCol.ButtonActive] = ButtonActive;
        c[(int)ImGuiCol.Header] = Accent with { W = 0.55f };
        c[(int)ImGuiCol.HeaderHovered] = Hex(0x3a3a3a);
        c[(int)ImGuiCol.HeaderActive] = Accent;
        c[(int)ImGuiCol.Separator] = Separator;
        c[(int)ImGuiCol.SeparatorHovered] = Accent;
        c[(int)ImGuiCol.SeparatorActive] = Accent;
        // Only dialog windows resize, so only they show a grip.
        c[(int)ImGuiCol.ResizeGrip] = Hex(0x3f3f3f);
        c[(int)ImGuiCol.ResizeGripHovered] = Accent;
        c[(int)ImGuiCol.ResizeGripActive] = AccentHover;
        c[(int)ImGuiCol.TextSelectedBg] = Accent with { W = 0.45f };
        c[(int)ImGuiCol.NavHighlight] = Vector4.Zero;
        c[(int)ImGuiCol.ModalWindowDimBg] = new Vector4(0, 0, 0, 0.5f);
        for (int i = 0; i < c.Length; i++) s.Colors[i] = c[i];
    }
}
