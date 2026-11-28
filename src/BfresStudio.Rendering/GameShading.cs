using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Sets up the view's own shader for a game's material: which program, and what <see cref="ShadingBinding"/> it is given.</summary>
/// <remarks>
/// What a material's textures mean comes from <see cref="GameSurfaces"/>, and each game's program and binding from its folder in <c>Shaders</c>. A program is compiled the first time one of its game's materials is drawn.
/// <see cref="Use"/> says false for a material or a game with no shader here. Reading a material is done once and kept until <see cref="Forget"/>. It is used from the GL thread only.
/// </remarks>
internal sealed class GameShading(GL gl) : IDisposable
{
    private readonly Dictionary<TextureGame, ShaderProgram> _programs = [];
    private readonly Dictionary<(TextureGame, MaterialData), ShadingBinding?> _bindings = [];

    private readonly record struct Shader(string File, Func<Surface, TextureSet, ShadingBinding> Bind);

    public bool Use(TextureGame? game, in ModelPiece piece, TextureSet textures, in Matrix4x4 viewProjection, Vector3 eye, ShadowMap? shadow)
    {
        if (game is not { } known || piece.Data is not { } material || Find(known, material, textures) is not { } binding || ShaderOf(known) is not { } shader) return false;
        if (!_programs.TryGetValue(known, out ShaderProgram? program)) _programs[known] = program = new ShaderProgram(gl, shader.File, ModelPass.Vertex, ShaderSource.Fragment(ShaderSource.Read(shader.File)));
        program.Use();
        program.Set("viewProjection", viewProjection);
        program.Set("eye", eye);
        program.Set("alphaFunction", piece.AlphaFunction);
        program.Set("alphaReference", piece.AlphaReference);
        binding.Values(program);
        if (binding.Sun is not null && shadow is { } cast) Shade(program, cast, binding.Textures.Count);
        // The last unit first, which leaves the first one active for the passes that follow.
        for (int unit = binding.Textures.Count - 1; unit >= 0; unit--)
        {
            ShadingTexture texture = binding.Textures[unit];
            program.Set($"{texture.Part}Map", unit);
            program.Set($"{texture.Part}Uv", texture.Uv);
            program.Set($"{texture.Part}Tiling", texture.Tiling);
            gl.ActiveTexture(TextureUnit.Texture0 + unit);
            gl.BindTexture(TextureTarget.Texture2D, texture.Texture);
        }

        return true;
    }

    // What this draws the material with, or null for a material or a game it does not draw.
    public ShadingBinding? BindingOf(TextureGame? game, MaterialData material, TextureSet textures) => game is { } known ? Find(known, material, textures) : null;

    // The materials and textures read so far belong to the document that is being let go of.
    public void Forget() => _bindings.Clear();

    public void Dispose()
    {
        Forget();
        foreach (ShaderProgram program in _programs.Values) program.Dispose();
        _programs.Clear();
    }

    // The shadow's picture takes the unit after the material's own.
    private void Shade(ShaderProgram program, in ShadowMap shadow, int unit)
    {
        program.Set("toSun", shadow.ToSun);
        program.Set("shadowFromWorld", shadow.FromWorld);
        program.Set("shadowReach", shadow.Reach);
        program.Set("shadowMap", unit);
        gl.ActiveTexture(TextureUnit.Texture0 + unit);
        gl.BindTexture(TextureTarget.Texture2D, shadow.Texture);
        gl.ActiveTexture(TextureUnit.Texture0);
    }

    private static Shader? ShaderOf(TextureGame game) => game switch
    {
        TextureGame.Totk => new Shader("Totk.frag", TotkShading.Bind),
        TextureGame.Oot => new Shader("Oot.frag", OotShading.Bind),
        _ => null,
    };

    private ShadingBinding? Find(TextureGame game, MaterialData material, TextureSet textures)
    {
        if (!_bindings.TryGetValue((game, material), out ShadingBinding? binding))
            _bindings[(game, material)] = binding = ShaderOf(game) is { } shader && GameSurfaces.Read(game, material) is { } surface ? shader.Bind(surface, textures) : null;
        return binding;
    }
}
