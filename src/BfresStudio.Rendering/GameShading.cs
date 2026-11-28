using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Sets up the view's own shader for a game's material: which program, which texture on which unit, and which channel and uvs of it.</summary>
/// <remarks>
/// What a material's textures mean comes from <see cref="GameSurfaces"/>, and each game's program from its folder in <c>Shaders</c>. A program is compiled the first time one of its game's materials is drawn.
/// <see cref="Use"/> says false for a material or a game with no shader here. Reading a material is done once and kept until <see cref="Forget"/>. It is used from the GL thread only.
/// </remarks>
internal sealed class GameShading(GL gl) : IDisposable
{
    // The mask of an absent scalar is zero, and this is the shine of a material with no mask for it.
    private const float PlainSpecular = 0.2f;

    // The parts of a surface in the order of their texture units; a program has a "Map" sampler and a "Uv" uniform for each.
    private static readonly string[] Names = ["albedo", "normal", "specular", "metal", "opacity", "glow"];

    private readonly Dictionary<TextureGame, ShaderProgram> _programs = [];
    private readonly Dictionary<(TextureGame, MaterialData), Binding?> _bindings = [];

    // A part with no texture on the card has handle 0 and an empty mask.
    private readonly record struct Part(uint Texture, Vector4 Mask, float Uv);

    private sealed record Binding(Part Albedo, Part Normal, Part Specular, Part Metal, Part Opacity, Part Glow, Vector3 Tint);

    public bool Use(TextureGame? game, MaterialData material, TextureSet textures, in Matrix4x4 viewProjection, Vector3 eye, int alphaFunction, float alphaReference)
    {
        if (game is not { } known) return false;
        if (!_bindings.TryGetValue((known, material), out Binding? binding)) _bindings[(known, material)] = binding = Bind(known, material, textures);
        if (binding is null || FileOf(known) is not { } file) return false;
        if (!_programs.TryGetValue(known, out ShaderProgram? program)) _programs[known] = program = new ShaderProgram(gl, file, ModelPass.Vertex, ShaderSource.Fragment(ShaderSource.Read(file)));
        program.Use();
        program.Set("viewProjection", viewProjection);
        program.Set("eye", eye);
        program.Set("alphaFunction", alphaFunction);
        program.Set("alphaReference", alphaReference);
        program.Set("hasAlbedo", binding.Albedo.Texture != 0 ? 1f : 0f);
        program.Set("hasNormal", binding.Normal.Texture != 0 ? 1f : 0f);
        program.Set("specularMask", binding.Specular.Mask);
        program.Set("specularBase", binding.Specular.Texture != 0 ? 0f : PlainSpecular);
        program.Set("metalMask", binding.Metal.Mask);
        program.Set("opacityMask", binding.Opacity.Mask);
        program.Set("opacityBase", binding.Opacity.Texture != 0 ? 0f : 1f);
        program.Set("glowTint", binding.Glow.Texture != 0 ? binding.Tint : Vector3.Zero);
        ReadOnlySpan<Part> parts = [binding.Albedo, binding.Normal, binding.Specular, binding.Metal, binding.Opacity, binding.Glow];
        // The last unit first, which leaves the first one active for the passes that follow.
        for (int unit = parts.Length - 1; unit >= 0; unit--)
        {
            program.Set($"{Names[unit]}Map", unit);
            program.Set($"{Names[unit]}Uv", parts[unit].Uv);
            gl.ActiveTexture(TextureUnit.Texture0 + unit);
            gl.BindTexture(TextureTarget.Texture2D, parts[unit].Texture);
        }

        return true;
    }

    // The materials and textures read so far belong to the document that is being let go of.
    public void Forget() => _bindings.Clear();

    public void Dispose()
    {
        Forget();
        foreach (ShaderProgram program in _programs.Values) program.Dispose();
        _programs.Clear();
    }

    private static string? FileOf(TextureGame game) => game == TextureGame.Totk ? "Totk.frag" : null;

    private static Binding? Bind(TextureGame game, MaterialData material, TextureSet textures)
    {
        if (GameSurfaces.Read(game, material) is not { } surface) return null;
        Part Read(SurfaceMap? map) => map is not null && textures.Handle(map.Texture) is var texture and not 0 ? new Part(texture, ChannelMask(map.Channel), map.Uv) : default;
        return new Binding(Read(surface.Albedo), Read(surface.Normal), Read(surface.Specular), Read(surface.Metal), Read(surface.Opacity), Read(surface.Glow?.Map), surface.Glow?.Tint ?? Vector3.Zero);
    }

    private static Vector4 ChannelMask(int channel) => new(channel == 0 ? 1 : 0, channel == 1 ? 1 : 0, channel == 2 ? 1 : 0, channel == 3 ? 1 : 0);
}
