using System.Security.Cryptography;
using BfresStudio.Import;
using BfresStudio.Rendering;
using BfresStudio.Shaded.King;
using OwlRenderingSharp.Games.Oot.Viewing;

namespace BfresStudio.Shaded;

/// <summary>The Add Material window's pictures of Ocarina of Time materials.</summary>
/// <remarks>The model is prepared and the wanted material is drawn on the shapes that use it, or on a sphere when none does.</remarks>
internal sealed class OwlCataloguePictures(StudioSettings settings, ShadedSettings look, ISharedContexts contexts) : CataloguePictures(settings, contexts, "Owl catalogue")
{
    private OwlSession? _session;
    private string? _open;

    protected override bool Available => OwlSession.Available;

    protected override Func<CancellationToken, ShadedFrame> Job(CataloguePreviewRequest request, string romfs)
    {
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        Look lighting = OwlSession.LookOf(look);
        OwlSession session = _session ??= new OwlSession(Renderer);
        return token =>
        {
            (ModelDocument document, _, string material) = CataloguePreviewModel.Build(request, sources);
            token.ThrowIfCancellationRequested();
            byte[] plain = document.Editor is { Dirty: true } editor ? editor.Write() : ModelFiles.ReadBytes(document.Path, sources);
            string identity = document.Path + "|" + Convert.ToHexString(SHA256.HashData(plain));
            if (_open != identity)
            {
                _open = null;
                session.Open(romfs, document.Path, sources, plain, lighting, Report, token);
                _open = identity;
            }

            token.ThrowIfCancellationRequested();
            ModelData data = document.Models[0];
            int index = data.Materials.ToList().FindIndex(m => m.Name == material);
            if (index < 0) throw new InvalidOperationException("The material is not in its model.");
            session.Apply(lighting);
            return session.Material(material, Size, OwlSession.MeshCamera(data, index), [.. data.Shapes.Select(s => s.Name)]);
        };
    }

    protected override void Close()
    {
        _open = null;
        _session?.Close();
    }
}
