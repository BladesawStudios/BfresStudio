namespace BfresStudio;

/// <summary>What the interface and the app's window tell each other.</summary>
/// <remarks>The app says how the window is, the interface says where it can be dragged and what the pointer looks like and asks for commands on it, and a drag of the camera asks for the pointer to be let loose.</remarks>
public sealed class HostWindow
{
    // The app hides the pointer and lets it travel past the screen edge.
    public bool CameraDragging { get; set; }

    public PointerShape Pointer { get; set; }

    // The top bar then holds the window buttons and drag area.
    public bool CustomTitleBar { get; set; }

    public bool Maximized { get; set; }

    // Window pixels in each unit the interface is laid out in.
    public float GuiScale { get; set; } = 1f;

    // The top bar's drag span in interface units, which the app scales to window pixels when Windows hit-tests the pointer.
    public (float From, float To, float Height) TitleDragRegion { get; set; }

    public event Action<WindowCommand>? CommandRequested;

    public void Request(WindowCommand command) => CommandRequested?.Invoke(command);
}
