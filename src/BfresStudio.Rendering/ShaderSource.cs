namespace BfresStudio.Rendering;

/// <summary>The shader files built into this assembly, from its <c>Shaders</c> folder.</summary>
/// <remarks>A fragment shader that shares code is the version line, then <c>Common.glsl</c>, then the shader's own body, so a body declares neither. One drawn on the model has <c>Openings.glsl</c> between.</remarks>
internal static class ShaderSource
{
    public static string Fragment(string body) => $"#version 430 core\n{Read("Common.glsl")}\n{body}";

    public static string OnModel(string name) => Fragment($"{Read("Openings.glsl")}\n{Read(name)}");

    public static string Read(string name)
    {
        using Stream stream = typeof(ShaderSource).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"The shader {name} is not built into the renderer.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
