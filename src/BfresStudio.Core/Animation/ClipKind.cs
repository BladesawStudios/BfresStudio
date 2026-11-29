namespace BfresStudio;

/// <summary>What an animation animates.</summary>
/// <remarks><see cref="Material"/> is a material clip that does not do just one of the things the other material kinds name.</remarks>
public enum ClipKind
{
    Skeletal,
    ShaderParameter,
    TextureMatrix,
    TexturePattern,
    MaterialVisibility,
    Material,
    BoneVisibility,
}

/// <summary>What follows from an animation's kind: what it is called, what it moves, and how a material clip's kind is told from what it holds.</summary>
/// <remarks>The three families are the files' own: skeleton clips, material clips and bone visibility clips. No two clips of one family share a name within a file.</remarks>
public static class ClipKinds
{
    public static string Label(this ClipKind kind) => kind switch
    {
        ClipKind.Skeletal => "Skeletal",
        ClipKind.ShaderParameter => "Shader parameter",
        ClipKind.TextureMatrix => "Texture SRT",
        ClipKind.TexturePattern => "Texture pattern",
        ClipKind.MaterialVisibility => "Material visibility",
        ClipKind.BoneVisibility => "Bone visibility",
        _ => "Material",
    };

    public static bool MovesMaterials(this ClipKind kind) => kind is not (ClipKind.Skeletal or ClipKind.BoneVisibility);

    // The word for what a clip of this kind finds in a model by name.
    public static string Targets(this ClipKind kind) => kind.MovesMaterials() ? "materials" : "bones";

    public static ClipKind Family(this ClipKind kind) => kind.MovesMaterials() ? ClipKind.Material : kind;

    // A parameter that holds a texture matrix, told by its name or by a curve past the four numbers of a vector.
    public static bool IsTextureMatrix(string param, IEnumerable<int> offsets) =>
        param.Contains("srt", StringComparison.OrdinalIgnoreCase) || param.Contains("tex_mtx", StringComparison.OrdinalIgnoreCase) || offsets.Any(o => o >= 16);

    public static ClipKind OfMaterial(bool parameters, bool matrices, bool patterns, bool visibility) => (parameters, matrices, patterns, visibility) switch
    {
        (true, false, false, false) => ClipKind.ShaderParameter,
        (false, true, false, false) => ClipKind.TextureMatrix,
        (false, false, true, false) => ClipKind.TexturePattern,
        (false, false, false, true) => ClipKind.MaterialVisibility,
        _ => ClipKind.Material,
    };
}
