using BfresStudio.Rendering;

namespace BfresStudio.UI;

/// <summary>The whole interface: places the areas for the window size and draws each one.</summary>
/// <remarks>
/// <see cref="Draw"/> runs once per frame between the controller's update and render and returns true when the user asked to quit. The shell owns the layout and the panels; the state and the
/// viewport renderer are handed in by the app.
/// </remarks>
public sealed class StudioShell
{
    private readonly ShellLayout _layout = new();
    private readonly TopBar _topBar = new();
    private readonly StatusBar _statusBar;
    private readonly OutlinerPanel _outliner = new();
    private readonly PropertiesPanel _properties;
    private readonly ViewportPanel _viewport;

    public StudioShell(StudioState state, ViewportRenderer renderer, string rendererName)
    {
        _statusBar = new StatusBar(rendererName);
        _properties = new PropertiesPanel(state);
        _viewport = new ViewportPanel(state, renderer);
    }

    public bool Draw(System.Numerics.Vector2 window)
    {
        _layout.Place(window);
        bool quit = _topBar.Draw(_layout.TopBar);
        _outliner.Draw(_layout.Left);
        _viewport.Draw(_layout.Viewport);
        _properties.Draw(_layout.Right);
        _statusBar.Draw(_layout.StatusBar);
        return quit;
    }
}
