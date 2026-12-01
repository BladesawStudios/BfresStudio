using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The preferences window: a dimmed backdrop and a centred rounded panel with a category list at the left and the category's settings at the right.</summary>
/// <remarks>
/// It is modal: the backdrop covers the whole window and takes the mouse, so nothing underneath reacts. Escape, the Done button or a click on the backdrop closes it. Changes apply at once
/// to <see cref="StudioSettings"/>, which the app saves when it changes, so there is no apply or cancel. Navigation holds the viewport controls, Game holds where the user's game files are and Updates what version runs.
/// </remarks>
public sealed class SettingsWindow(StudioState state)
{
    private const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoScrollWithMouse;
    private const float SidebarWidth = 150f, FooterHeight = 44f;

    private static readonly string[] Categories = ["Navigation", "Game", "Updates"];
    private int _category;
    private bool _wasOpen;

    public void Draw(Vector2 window)
    {
        if (!state.SettingsOpen)
        {
            _wasOpen = false;
            return;
        }

        // Both windows are brought to the front once, when the window opens; focusing them every frame would cancel a button press in progress.
        bool opening = !_wasOpen;
        _wasOpen = true;
        Vector2 size = new(MathF.Min(740f, window.X - 80f), MathF.Min(520f, window.Y - 80f));
        Rect panel = new((window.X - size.X) / 2f, (window.Y - size.Y) / 2f, size.X, size.Y);

        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(window);
        if (opening) ImGui.SetNextWindowFocus();
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0f, 0f, 0f, 0.55f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        ImGui.Begin("Preferences backdrop", Flags);
        bool outside = ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !panel.Contains(ImGui.GetMousePos());
        ImGui.End();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();

        ImGui.SetNextWindowPos(panel.Min);
        ImGui.SetNextWindowSize(panel.Size);
        if (opening) ImGui.SetNextWindowFocus();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Theme.AreaRounding + 2f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.Area);
        ImGui.Begin("Preferences", Flags);
        Header(panel.Width);
        Sidebar(panel.Height);
        Page(panel.Width, panel.Height);
        Footer(panel);
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);

        if (outside || ImGui.IsKeyPressed(ImGuiKey.Escape)) state.SettingsOpen = false;
    }

    private static void Header(float width)
    {
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 origin = ImGui.GetWindowPos();
        draw.AddRectFilled(origin, origin + new Vector2(width, Theme.HeaderHeight), ImGui.GetColorU32(Theme.Header), Theme.AreaRounding + 2f, ImDrawFlags.RoundCornersTop);
        draw.AddLine(origin + new Vector2(0, Theme.HeaderHeight), origin + new Vector2(width, Theme.HeaderHeight), ImGui.GetColorU32(Theme.Separator));
        ImGui.SetCursorPos(new Vector2(12, 3));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Preferences");
    }

    private void Sidebar(float height)
    {
        ImGui.SetCursorPos(new Vector2(8, Theme.HeaderHeight + 8));
        ImGui.BeginChild("categories", new Vector2(SidebarWidth - 8f, height - Theme.HeaderHeight - FooterHeight - 16f));
        for (int i = 0; i < Categories.Length; i++)
        {
            Vector2 at = ImGui.GetCursorScreenPos();
            if (ImGui.Selectable("##category" + i, i == _category, ImGuiSelectableFlags.None, new Vector2(0, 24))) _category = i;
            ImGui.GetWindowDrawList().AddText(at + new Vector2(10, 4), ImGui.GetColorU32(Theme.TextBright), Categories[i]);
        }
        ImGui.EndChild();
    }

    private void Page(float width, float height)
    {
        ImGui.SetCursorPos(new Vector2(SidebarWidth, Theme.HeaderHeight + 1f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 8));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.TabBody);
        ImGui.BeginChild("page", new Vector2(width - SidebarWidth - 8f, height - Theme.HeaderHeight - FooterHeight - 8f), ImGuiChildFlags.AlwaysUseWindowPadding);
        if (_category == 0) Navigation();
        else if (_category == 1) Game();
        else UpdatesPage.Draw(state);
        ImGui.EndChild();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
    }

    private void Navigation()
    {
        StudioSettings settings = state.Settings;
        using (Section section = Section.Begin("Viewport Controls"))
        {
            if (section.Open)
            {
                int style = (int)settings.Navigation;
                if (Props.Segmented("Style", ref style, ["Blender", "Unity"])) settings.Navigation = (NavigationStyle)style;
                float orbit = settings.OrbitSensitivity, zoom = settings.ZoomSpeed, fly = settings.FlySpeed;
                bool invert = settings.InvertZoom;
                if (Props.Slider("Orbit Sensitivity", ref orbit, 0.2f, 3f, "%.2f")) settings.OrbitSensitivity = orbit;
                if (Props.Slider("Zoom Speed", ref zoom, 0.2f, 3f, "%.2f")) settings.ZoomSpeed = zoom;
                if (settings.Navigation == NavigationStyle.Unity && Props.Slider("Fly Speed", ref fly, 0.1f, 5f, "%.2f")) settings.FlySpeed = fly;
                if (Props.Check("Invert Zoom", ref invert)) settings.InvertZoom = invert;
            }
        }

        using Section controls = Section.Begin($"{settings.Navigation} Controls");
        if (!controls.Open) return;
        foreach (NavigationBinding binding in NavigationBindings.For(settings.Navigation))
        {
            ImGui.AlignTextToFramePadding();
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(binding.Action);
            ImGui.PopStyleColor();
            ImGui.SameLine(Theme.LabelWidth + 70f);
            ImGui.TextUnformatted(binding.Input);
        }
    }

    private void Game()
    {
        StudioSettings settings = state.Settings;
        using Section section = Section.Begin("Romfs Paths");
        if (!section.Open) return;
        GeneralPage.Dim("Your game dumps: the romfs folder of each game you work with.");
        GeneralPage.Dim("Compressed files (.zs) are opened with their ZSTD dictionaries, tried path by path. A romfs found above an opened file is offered to you.");
        GeneralPage.Dim("The decompiled view reads the game's shaders and textures from these folders. Nothing from the game is copied or shared.");
        ImGui.Dummy(new Vector2(0, 4));
        string? remove = null;
        IReadOnlyList<string> sources = settings.RomfsPaths;
        if (sources.Count == 0) GeneralPage.Dim("No romfs paths yet.");
        for (int i = 0; i < sources.Count; i++)
        {
            ImGui.AlignTextToFramePadding();
            bool exists = Directory.Exists(sources[i]);
            ImGui.PushStyleColor(ImGuiCol.Text, exists ? Theme.TextBright : Theme.TextDim);
            ImGui.TextUnformatted((i + 1) + "  " + Props.Fit(sources[i] + (exists ? "" : "  (missing)"), ImGui.GetContentRegionAvail().X - 90f));
            ImGui.PopStyleColor();
            ImGui.SameLine(ImGui.GetContentRegionMax().X - 76f);
            if (ImGui.Button("Remove##source" + i, new Vector2(76, 0))) remove = sources[i];
        }

        if (remove is not null) settings.RemoveRomfsPath(remove);
        ImGui.Dummy(new Vector2(0, 4));
        if (ImGui.Button("Add Folder...", new Vector2(120, 0))) state.RequestBrowseRomfs();
        if (state.Shaded is { Status.Length: > 0 } shaded)
        {
            ImGui.Dummy(new Vector2(0, 6));
            GeneralPage.Dim(shaded.Status);
        }

        ImGui.Dummy(new Vector2(0, 10));
        using Section cache = Section.Begin("Game Cache");
        if (!cache.Open) return;
        GeneralPage.Dim("What the decompiled view prepares from your game files (shader archives, model packs, shared assets) is kept so a model opens faster the next time. It is made again whenever it is needed.");
        ImGui.Dummy(new Vector2(0, 4));
        GeneralPage.Dim($"Using {GameCache.Size() / 1048576.0:N1} MB in {GameCache.Folder}");
        ImGui.Dummy(new Vector2(0, 4));
        if (ImGui.Button("Delete Cache", new Vector2(120, 0))) state.ClearGameCache();
    }

    private void Footer(Rect panel)
    {
        ImGui.SetCursorPos(new Vector2(14, panel.Height - FooterHeight + 12f));
        GeneralPage.Dim("Changes apply immediately and are saved automatically.");
        Vector2 button = new(90, 26);
        ImGui.SetCursorPos(new Vector2(panel.Width - button.X - 12f, panel.Height - FooterHeight + 9f));
        if (ImGui.Button("Done", button)) state.SettingsOpen = false;
    }
}
