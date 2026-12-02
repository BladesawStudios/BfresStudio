using System.Numerics;

namespace BfresStudio;

/// <summary>One open file and everything the studio remembers about it while another tab is in front: what is selected, what the view hides, the camera and the inspector's choices.</summary>
/// <remarks>The document is the one that file holds now; the studio keeps it current for the tab in front. Documents are immutable, so tabs never share an edit.</remarks>
public sealed class FileTab
{
    internal FileTab(ModelDocument document) => Document = document;

    public ModelDocument Document { get; internal set; }

    public string Path => Document.Path;

    public string Name => System.IO.Path.GetFileName(Document.Path);

    public bool Dirty => Document.Editor?.Dirty == true;

    internal SelectionMemo? Selection { get; set; }

    internal HiddenMemo? Hidden { get; set; }

    internal OrbitCamera? Camera { get; set; }

    internal int SelectedTexture { get; set; } = -1;

    internal int SelectedLayer { get; set; }

    internal InspectorTab Tab { get; set; }
}

/// <summary>What a tab remembers of the selection.</summary>
internal sealed record SelectionMemo(ShapeSelection? Shape, IReadOnlyList<ShapeSelection> Shapes, BoneSelection? Bone, MaterialSelection? Material);

/// <summary>What a tab remembers of what the view hides.</summary>
internal sealed record HiddenMemo(IReadOnlyList<ShapeSelection> Shapes, IReadOnlyList<BoneSelection> Bones);

/// <summary>The open files, in the order of their tabs, and which one is in front.</summary>
/// <remarks>
/// The studio shows the tab in front through its own state, so the panels, the renderer and the saving never know there are several. Changing the tab goes through <see cref="StudioState.Show"/>, which
/// stores the one leaving and brings the other back.
/// </remarks>
public sealed class FileTabs
{
    private readonly List<FileTab> _all = [];

    public IReadOnlyList<FileTab> All => _all;

    public int Active { get; internal set; } = -1;

    public FileTab? Current => (uint)Active < (uint)_all.Count ? _all[Active] : null;

    public bool AnyDirty => _all.Any(t => t.Dirty);

    // The tab that holds this file, if one does.
    public FileTab? Find(string path) => _all.FirstOrDefault(t => SamePath(t.Path, path));

    internal void Add(FileTab tab)
    {
        _all.Add(tab);
        Active = _all.Count - 1;
    }

    // The tab next to it comes to the front, as in a browser.
    internal void Remove(FileTab tab)
    {
        int index = _all.IndexOf(tab);
        bool front = index == Active;
        _all.RemoveAt(index);
        if (index < Active) Active--;
        else if (front) Active = Math.Min(index, _all.Count - 1);
    }

    private static bool SamePath(string a, string b) => string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
