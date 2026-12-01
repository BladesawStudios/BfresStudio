namespace BfresStudio;

/// <summary>One rendered picture of the model by the game's own shaders: straight-alpha RGBA, top row first, with the background transparent.</summary>
/// <remarks>
/// A picture is either bytes in <see cref="Rgba"/> or a texture on the card, with <see cref="Rgba"/> empty. A picture of the viewport is made in the background and shown after the view may
/// have moved on, so it carries the camera it was taken with.
/// </remarks>
public sealed record ShadedFrame(int Width, int Height, byte[] Rgba)
{
    // Zero when the picture is bytes.
    public uint Texture { get; init; }

    // Null unless it pictures the viewport.
    public OrbitCamera? Camera { get; init; }
}

/// <summary>What the Add Material window wants a picture of: a material of one of the game's models, either on that model as it is (<see cref="Target"/> null) or put on an object of the open model.</summary>
/// <param name="Key">Names the picture: the same key is the same picture, so asking again every frame costs nothing and a different key replaces whatever has not started.</param>
/// <param name="ModelPath">The game's model file the material is from (a full path).</param>
/// <param name="Material">The name of the material to see: in that file, or, with a target, in the copy of the open model once the edit is made.</param>
/// <param name="Target">The open model, or null for the material on its own model.</param>
/// <param name="Placement">The edit that puts the material into the open model; the picture is made from a copy of the model with it applied, so the open model is never changed.</param>
/// <param name="TargetModel">The position in the target of the model the edit puts the material in.</param>
public sealed record CataloguePreviewRequest(string Key, string ModelPath, string Material, ModelDocument? Target = null, ModelEdit? Placement = null, int TargetModel = 0)
{
    // A material added only for a picture gets this unused name. A replacing one keeps the replaced name.
    public const string AddedName = "__preview";
}

/// <summary>Whatever draws the Shaded render mode: the bridge to the game's renderer, which the app supplies.</summary>
/// <remarks>
/// It lives in Core so the renderer and the panels can use it without knowing the game libraries. <see cref="Render"/> returns the same <see cref="ShadedFrame"/> object while nothing
/// has changed, so the caller uploads a new image only when the reference changes, and returns null while the model or the shaders are not ready; <see cref="Status"/> then says why.
/// </remarks>
public interface IShadedProvider
{
    // One line saying what is missing, being prepared or failed.
    string Status { get; }

    // None until a renderer takes the model up.
    ShadedOptions Options { get; }

    bool Busy { get; }

    // A short title for what Busy is doing.
    string Activity { get; }

    // 0 to 1, or negative when unknown.
    float Progress { get; }

    // Returns each failure once. Status keeps saying it.
    ShadedFailure? TakeFailure();

    // Closes everything open in the cache folder so it can be deleted. Models are prepared again on the next draw.
    void ReleaseCache();

    // Null when closed.
    void DocumentChanged(ModelDocument? document);

    ShadedFrame? Render(OrbitCamera camera, int width, int height);

    // Called after edits and undo. Hiding, deleting and parameter changes apply live; anything else re-prepares the model while the old picture stays up.
    void DocumentEdited(ModelDocument document);

    // Previews parameters without making them the open document. Null goes back.
    void Preview(ModelDocument? shown);

    void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials);

    // Null is the file's own pose. Thumbnails stay unposed.
    void Pose(PosedFrame? frame);

    // One material on a preview shape, or null while not ready; cached until the lighting changes. Starts preparation even in other render modes.
    ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape);

    // One material on a game model, drawn in the background and null until ready. Only the latest request is kept, and its model file is a full path.
    ShadedFrame? CataloguePreview(CataloguePreviewRequest request);

    // Progress or why there is no picture; empty otherwise.
    string CatalogueNote { get; }
}
