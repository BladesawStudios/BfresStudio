namespace BfresStudio;

/// <summary>One rendered picture of the model by the game's own shaders: straight-alpha RGBA, top row first, with the background transparent.</summary>
/// <remarks>
/// A picture is either bytes in <see cref="Rgba"/> or a texture on the card, with <see cref="Rgba"/> empty. A picture of the viewport is made in the background and shown after the view may
/// have moved on, so it carries the camera it was taken with.
/// </remarks>
public sealed record ShadedFrame(int Width, int Height, byte[] Rgba)
{
    // The GL texture holding a picture that stays on the card; zero for one in bytes.
    public uint Texture { get; init; }

    // Null for a picture that is not of the viewport.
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
    /// <summary>The name a material added for a picture is given, which nothing in a model is called.</summary>
    /// <remarks>A material that takes another's place keeps that one's name instead.</remarks>
    public const string AddedName = "__preview";
}

/// <summary>Whatever draws the Shaded render mode: the bridge to the game's renderer, which the app supplies.</summary>
/// <remarks>
/// It lives in Core so the renderer and the panels can use it without knowing the game libraries. <see cref="Render"/> returns the same <see cref="ShadedFrame"/> object while nothing
/// has changed, so the caller uploads a new image only when the reference changes, and returns null while the model or the shaders are not ready; <see cref="Status"/> then says why.
/// </remarks>
public interface IShadedProvider
{
    /// <summary>A short line for the user: what is missing, what is being prepared (the shaders and each model are prepared on their own), or what failed.</summary>
    string Status { get; }

    /// <summary>True while the opened model is being prepared in the background.</summary>
    bool Busy { get; }

    /// <summary>What <see cref="Busy"/> is doing, as a short title.</summary>
    string Activity { get; }

    /// <summary>How far along the preparation is, from 0 to 1, or a negative number when it cannot say (the bar then just shows activity).</summary>
    float Progress { get; }

    /// <summary>A failure not yet taken, once, or null. <see cref="Status"/> goes on saying what failed.</summary>
    ShadedFailure? TakeFailure();

    /// <summary>Lets go of everything the provider has open in the game cache folder, so the folder can be deleted. The model is prepared again the next time something is drawn.</summary>
    void ReleaseCache();

    /// <summary>Tells the provider a different file was opened, or none.</summary>
    void DocumentChanged(ModelDocument? document);

    ShadedFrame? Render(OrbitCamera camera, int width, int height);

    /// <summary>Tells the provider the open document was edited (or an edit undone or redone). Shapes and materials are found by name, so deleting, hiding and bringing back things only changes what is drawn; and a changed parameter is written into the picture's model; anything else the picture was prepared without (a new object, material, texture or skeleton, a rename, a shader setting) has the model prepared again from the file as it is now, the picture staying up until then.</summary>
    void DocumentEdited(ModelDocument document);

    /// <summary>Draws the parameters as this document has them, from the next picture on and without taking it as the opened one, until the next call or edit; null goes back to the opened document. Material thumbnails follow it as they are drawn.</summary>
    void Preview(ModelDocument? shown);

    /// <summary>Sets which materials (by their position in the document now) <see cref="Render"/> leaves out; the next picture is drawn without their shapes.</summary>
    void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials);

    /// <summary>Draws the open model in this pose from the next picture on, or as the file has it for null; material thumbnails and catalogue pictures stay unposed.</summary>
    void Pose(PosedFrame? frame);

    /// <summary>A snapshot of one material drawn with the game's shaders on a sphere or on the shapes of the file that use it, from a fixed angle and framed to fill the picture, or null while the model or the shaders are not ready.</summary>
    /// <remarks>
    /// Each material is drawn once and the picture is kept, so asking every frame costs nothing; it is drawn again only after the lighting settings change and settle. It starts the same
    /// preparation <see cref="Render"/> does, so it works while the viewport is in another render mode. The same <see cref="ShadedFrame"/> object comes back until the picture is redrawn.
    /// </remarks>
    ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape);

    /// <summary>A picture of one model file of the game with only the named material drawn, for the Add Material window. It is made on a background thread of its own, so asking never waits: null comes back until the picture is there, and only the latest ask is kept, so quickly switching between materials costs nothing for the ones passed over.</summary>
    /// <param name="modelPath">The model file (a full path in the game's romfs).</param>
    ShadedFrame? CataloguePreview(CataloguePreviewRequest request);

    /// <summary>What <see cref="CataloguePreview"/> is doing or why it has no picture ("Drawing...", "Not available for this game"), or an empty string.</summary>
    string CatalogueNote { get; }
}
