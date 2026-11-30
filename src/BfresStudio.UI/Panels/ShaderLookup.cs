namespace BfresStudio.UI;

/// <summary>Asks, away from the interface, what the shader settings of the shown material can be changed to.</summary>
/// <remarks>
/// The answer is kept while what it depends on stays the same: the file, the shader, the options and the render infos that choose the shader. A change to anything else asks nothing again, so the
/// lists do not blink as a value is changed.
/// </remarks>
internal sealed class ShaderLookup(StudioState state)
{
    private MaterialData? _of;
    private string? _depends;
    private Task<MaterialShaders>? _asked;

    // Null while the answer is being worked out.
    public MaterialShaders? Of(ModelDocument document, MaterialData material)
    {
        if (state.Shaders is not { } source) return MaterialShaders.Locked("Shader settings cannot be changed here.");
        if (!ReferenceEquals(material, _of))
        {
            _of = material;
            string depends = Depends(document, material);
            if (depends != _depends) (_depends, _asked) = (depends, Task.Run(() => source.Of(document, material)));
        }

        return _asked is { IsCompletedSuccessfully: true } done ? done.Result : _asked is { IsFaulted: true } failed ? MaterialShaders.Locked(failed.Exception.GetBaseException().Message) : null;
    }

    private static string Depends(ModelDocument document, MaterialData material) => string.Join('|',
    [
        document.Path, material.ShaderArchive, material.ShadingModel,
        .. material.Options.Select(o => $"{o.Key}={o.Value}"),
        .. (material.RenderInfos ?? []).Where(r => RenderInfoWords.ChoosesShader(r.Name)).Select(r => $"{r.Name}={string.Join(' ', r.Words)}"),
    ]);
}
