namespace BfresStudio;

/// <summary>One rendered picture of the model by the game's own shaders: straight-alpha RGBA bytes, top row first, with the background transparent.</summary>
public sealed record ShadedFrame(int Width, int Height, byte[] Rgba);

/// <summary>Whatever draws the Shaded render mode: the bridge to the game's renderer, which the app supplies.</summary>
/// <remarks>
/// It lives in Core so the renderer and the panels can use it without knowing the game libraries. <see cref="Render"/> returns the same <see cref="ShadedFrame"/> object while nothing
/// has changed, so the caller uploads a new image only when the reference changes, and returns null while the model or the shaders are not ready; <see cref="Status"/> then says why.
/// </remarks>
public interface IShadedProvider
{
    /// <summary>A short line for the user: what is missing, what is being prepared (the shaders and each model are prepared on their own), or what failed.</summary>
    string Status { get; }

    /// <summary>True when the prepared shaders exist, so a model can be drawn.</summary>
    bool ShadersReady { get; }

    /// <summary>Tells the provider a different file was opened, or none.</summary>
    void DocumentChanged(ModelDocument? document);

    ShadedFrame? Render(OrbitCamera camera, int width, int height);
}
