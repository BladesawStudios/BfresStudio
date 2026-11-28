namespace BfresStudio.Rendering;

/// <summary>The shader files built into this assembly, from its <c>Shaders</c> folder.</summary>
/// <remarks>A fragment shader of the model view is the version line, then <c>Common.glsl</c>, then the shader's own body, so a body declares neither.</remarks>
internal static class ShaderSource
{
    public static string Fragment(string body) => $"#version 430 core\n{Read("Common.glsl")}\n{body}";

    public static string Read(string name)
    {
        using Stream stream = typeof(ShaderSource).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"The shader {name} is not built into the renderer.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
