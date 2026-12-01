namespace BfresStudio;

/// <summary>What the interface and the app's window tell each other.</summary>
/// <remarks>The app says how the window is, the interface says where it can be dragged and what the pointer looks like and asks for commands on it, and a drag of the camera asks for the pointer to be let loose.</remarks>
public sealed class HostWindow
{
    // True while a drag is moving the camera, so the app hides the pointer and lets it travel without reaching the edge of the screen.
    public bool CameraDragging { get; set; }

    // The shape the pointer takes over what is under it.
    public PointerShape Pointer { get; set; }

    // True when the app draws the window's title bar itself, so the top bar carries the window buttons and a drag region.
    public bool CustomTitleBar { get; set; }

    public bool Maximized { get; set; }

    // The horizontal span of the top bar, in interface pixels, where pressing and dragging moves the window; the app reads it when Windows asks what lies under the pointer.
    public (float From, float To, float Height) TitleDragRegion { get; set; }

    public event Action<WindowCommand>? CommandRequested;

    public void Request(WindowCommand command) => CommandRequested?.Invoke(command);
}
