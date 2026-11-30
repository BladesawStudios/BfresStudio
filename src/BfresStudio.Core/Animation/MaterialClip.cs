namespace BfresStudio;

/// <summary>One number of a shader parameter over time.</summary>
/// <remarks><see cref="Offset"/> is the byte of the parameter's value that the curve gives. <see cref="Integer"/> marks a whole number, such as a texture matrix's mode.</remarks>
public sealed record ParamCurve(int Offset, Curve Curve, bool Integer = false);

/// <summary>The curves that drive one shader parameter of a material.</summary>
/// <remarks>A number of the parameter without a curve keeps the material's own.</remarks>
public sealed record ParamTrack(string Param, IReadOnlyList<ParamCurve> Curves)
{
    public bool IsTextureMatrix => ClipKinds.IsTextureMatrix(Param, Curves.Select(c => c.Offset));

    // What the number at a byte of the parameter is called.
    public string Field(int offset) => IsTextureMatrix
        ? offset switch { 0 => "Mode", 4 => "Scale X", 8 => "Scale Y", 12 => "Rotation", 16 => "Shift X", 20 => "Shift Y", _ => $"+{offset}" }
        : offset switch { 0 => "X", 4 => "Y", 8 => "Z", 12 => "W", _ => $"+{offset}" };
}

/// <summary>Which texture one of a material's samplers shows over time.</summary>
/// <remarks>The curve's value is an index into the clip's <see cref="MaterialClip.Textures"/>.</remarks>
public sealed record PatternTrack(string Sampler, Curve Texture);

/// <summary>What a material clip does to one material, found in a model by the material's name.</summary>
/// <remarks>Where there is a <see cref="Visibility"/> curve, the material is drawn while it is on, whatever the file says.</remarks>
public sealed record MaterialTrack(string Material, IReadOnlyList<ParamTrack> Params, IReadOnlyList<PatternTrack> Patterns, Curve? Visibility = null);

/// <summary>An animation of materials: their shader parameters, the textures on their samplers and whether they are drawn.</summary>
/// <remarks>
/// A clip belongs to no one model. It plays on every material that bears the name of one of its tracks. <see cref="Textures"/> are the names its patterns choose from, and <see cref="Images"/> holds the
/// pictures of those that the model's own file may not have; a name with no picture anywhere leaves the sampler as it is.
/// </remarks>
public sealed record MaterialClip(string Name, int FrameCount, bool Loop, IReadOnlyList<MaterialTrack> Tracks) : AnimationClip(Name, FrameCount, Loop)
{
    public IReadOnlyList<string> Textures { get; init; } = [];

    public IReadOnlyList<TextureImage> Images { get; init; } = [];

    public override ClipKind Kind => ClipKinds.OfMaterial(
        Tracks.Any(t => t.Params.Any(p => !p.IsTextureMatrix)),
        Tracks.Any(t => t.Params.Any(p => p.IsTextureMatrix)),
        Tracks.Any(t => t.Patterns.Count > 0),
        Tracks.Any(t => t.Visibility is not null));

    public override IEnumerable<string> Targets => Tracks.Select(t => t.Material);

    protected override IEnumerable<float> Keyed() => Tracks.SelectMany(Curves).SelectMany(c => c.Keys.Select(k => k.Frame));

    protected override IEnumerable<Curve> Held() => Tracks.SelectMany(Curves);

    private static IEnumerable<Curve> Curves(MaterialTrack track)
    {
        IEnumerable<Curve> curves = track.Params.SelectMany(p => p.Curves.Select(c => c.Curve)).Concat(track.Patterns.Select(p => p.Texture));
        return track.Visibility is { } visibility ? curves.Append(visibility) : curves;
    }
}
