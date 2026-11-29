using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>One document's geometry and textures on the card, as the passes draw them: a <see cref="ModelPiece"/> for each shape with triangles, in the pose last given.</summary>
/// <remarks>
/// The textures are a <see cref="TextureSet"/> handed in or made here, and all of it that is not on the card yet goes up at once. <see cref="Mesh"/> and <see cref="Palette"/> are null for a document
/// that draws nothing. It owns what it made and is used from the GL thread only.
/// </remarks>
internal sealed class ModelPieces : IDisposable
{
    private readonly ModelPiece[] _resting = [];
    private readonly ModelPiece[] _posed = [];
    private readonly SkinBounds[] _bounds = [];

    public ModelPieces(GL gl, ModelDocument document, TextureSet? textures)
    {
        Textures = textures ?? new TextureSet(gl, document);
        Textures.Upload(TimeSpan.MaxValue);
        Game = GameProfiles.Detect(document);
        (int Model, int Index, ShapeData Data)[] shapes = [.. document.Models.SelectMany((model, m) => model.Shapes.Select((shape, s) => (m, s, shape))).Where(s => s.shape.Indices.Length > 0)];
        if (shapes.Length == 0) return;
        Palette = new SkinPalette(gl, document);
        Mesh = new ModelMesh(gl, [.. shapes.Select(s => (s.Data, Palette.BonesOf(s.Model)))]);
        _bounds = [.. shapes.Select(s => new SkinBounds(s.Data))];
        _resting = new ModelPiece[shapes.Length];
        int index = 0;
        for (int i = 0; i < shapes.Length; i++)
        {
            var (m, s, shape) = shapes[i];
            ModelData model = document.Models[m];
            MaterialData? material = shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count ? model.Materials[shape.MaterialIndex] : null;
            _resting[i] = Dressed(new ModelPiece(m, s, shape.MaterialIndex, null, index, shape.Indices.Length, shape.Min, shape.Max, default, 0, 0f), material);
            index += shape.Indices.Length;
        }

        _posed = [.. _resting];
    }

    public IReadOnlyList<ModelPiece> All => _posed;

    public ModelMesh? Mesh { get; }

    public SkinPalette? Palette { get; }

    public TextureSet Textures { get; }

    // The game the document was detected as.
    public TextureGame? Game { get; }

    // Draws in this pose from now on, or as the file has the model for null. A material that was posed and is drawn with no longer is told to forget.
    public void Pose(PosedFrame? frame, Action<MaterialData> forget)
    {
        if (Palette is null) return;
        Palette.Set(frame);
        if (frame is not null) Textures.Bring(frame.Images);
        for (int i = 0; i < _posed.Length; i++)
        {
            ModelPiece piece = _resting[i];
            if (_posed[i].Data is { } before && !ReferenceEquals(before, piece.Data)) forget(before);
            if (frame is not null && frame.Materials.TryGetValue(new MaterialSelection(piece.Model, piece.Material), out MaterialData? posed)) piece = Dressed(piece, posed);
            // The boxes the sun's view is fitted to move with the pieces.
            (var min, var max) = frame is not null && piece.Model < frame.Models.Count && frame.Models[piece.Model] is { } pose ? _bounds[i].Posed(pose.Skin) : _bounds[i].Bind;
            _posed[i] = piece with { Min = min, Max = max };
        }
    }

    public void Dispose()
    {
        Textures.Dispose();
        Mesh?.Dispose();
        Palette?.Dispose();
    }

    // The piece drawn with a material: its alpha test, and the colour texture the view's own shading draws it with.
    private ModelPiece Dressed(ModelPiece piece, MaterialData? material) => piece with
    {
        Data = material,
        Albedo = ShadingTexture.Of("albedo", material is null ? null : AlbedoLayout.Of(material), Textures),
        AlphaFunction = AlphaFunctionNumber(material?.AlphaClip),
        AlphaReference = material?.AlphaClip?.Reference ?? 0f,
    };

    // 0 for a material with no alpha test; otherwise 1 to 8 for never, less, equal, lequal, greater, notequal, gequal, always.
    private static int AlphaFunctionNumber(AlphaClip? clip) => clip is null ? 0 : clip.Function switch
    {
        "never" => 1, "less" => 2, "equal" => 3, "lequal" => 4, "greater" => 5, "notequal" => 6, "gequal" => 7, "always" => 8, _ => 7,
    };
}
