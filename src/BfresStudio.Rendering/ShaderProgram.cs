using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>A linked vertex and fragment shader pair with typed uniform setters.</summary>
/// <remarks>Uniform locations are looked up once per name. A uniform the driver optimised away is ignored by the setters, so a shader can drop one without the caller changing.</remarks>
public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, int> _locations = [];
    private uint _handle;

    public ShaderProgram(GL gl, string name, string vertex, string fragment)
    {
        _gl = gl;
        uint vs = Compile(ShaderType.VertexShader, name, vertex), fs = Compile(ShaderType.FragmentShader, name, fragment);
        _handle = gl.CreateProgram();
        gl.AttachShader(_handle, vs);
        gl.AttachShader(_handle, fs);
        gl.LinkProgram(_handle);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
        gl.GetProgram(_handle, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0) throw new GlException("link", name, gl.GetProgramInfoLog(_handle));
    }

    public void Use() => _gl.UseProgram(_handle);

    public void Set(string name, in Matrix4x4 value)
    {
        int at = Location(name);
        if (at >= 0) _gl.UniformMatrix4(at, 1, false, MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in value.M11), 16));
    }

    // For a mat3x2, which takes a point and a 1 to a point.
    public void Set(string name, in Matrix3x2 value)
    {
        int at = Location(name);
        if (at >= 0) _gl.UniformMatrix3x2(at, 1, false, MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in value.M11), 6));
    }

    public void Set(string name, Vector4 value)
    {
        int at = Location(name);
        if (at >= 0) _gl.Uniform4(at, value.X, value.Y, value.Z, value.W);
    }

    public void Set(string name, Vector3 value)
    {
        int at = Location(name);
        if (at >= 0) _gl.Uniform3(at, value.X, value.Y, value.Z);
    }

    public void Set(string name, Vector2 value)
    {
        int at = Location(name);
        if (at >= 0) _gl.Uniform2(at, value.X, value.Y);
    }

    public void Set(string name, int value)
    {
        int at = Location(name);
        if (at >= 0) _gl.Uniform1(at, value);
    }

    public void Set(string name, float value)
    {
        int at = Location(name);
        if (at >= 0) _gl.Uniform1(at, value);
    }

    public void Dispose()
    {
        if (_handle == 0) return;
        _gl.DeleteProgram(_handle);
        _handle = 0;
    }

    private int Location(string name)
    {
        if (!_locations.TryGetValue(name, out int at)) _locations[name] = at = _gl.GetUniformLocation(_handle, name);
        return at;
    }

    private uint Compile(ShaderType type, string name, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int ok);
        if (ok == 0) throw new GlException("compile " + type, name, _gl.GetShaderInfoLog(shader));
        return shader;
    }
}
