using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The bone matrices the geometry's vertex shader skins with, on the card: every model's bones one after another, behind one matrix that leaves a vertex where it is.</summary>
/// <remarks>
/// A vertex names matrices of this list, so posing a document is writing the list and the geometry is never uploaded again. The first matrix is for vertices no bone pulls on. A model with no pose has
/// matrices that move nothing, which is the bind pose the geometry is stored in. It owns its buffer and is used from the GL thread only.
/// </remarks>
internal sealed class SkinPalette : IDisposable
{
    // The binding of the shader's storage block.
    private const uint Binding = 0;

    private readonly GL _gl;
    private readonly uint _buffer;
    private readonly (int First, int Count)[] _models;
    private readonly Matrix4x4[] _matrices;

    public SkinPalette(GL gl, ModelDocument document)
    {
        _gl = gl;
        _models = new (int, int)[document.Models.Count];
        int next = 1;
        for (int m = 0; m < _models.Length; m++)
        {
            _models[m] = (next, document.Models[m].Skeleton.Count);
            next += _models[m].Count;
        }

        _matrices = new Matrix4x4[next];
        Array.Fill(_matrices, Matrix4x4.Identity);
        _buffer = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, _buffer);
        gl.BufferData<Matrix4x4>(BufferTargetARB.ShaderStorageBuffer, _matrices, BufferUsageARB.DynamicDraw);
        gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, 0);
    }

    // Where a model's bones are in the list, and how many they are.
    public (int First, int Count) BonesOf(int model) => _models[model];

    public void Set(PosedFrame? frame)
    {
        for (int m = 0; m < _models.Length; m++)
        {
            Span<Matrix4x4> own = _matrices.AsSpan(_models[m].First, _models[m].Count);
            if (frame is not null && m < frame.Models.Count && frame.Models[m] is { } pose && pose.Skin.Length == own.Length) pose.Skin.CopyTo(own);
            else own.Fill(Matrix4x4.Identity);
        }

        _gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, _buffer);
        _gl.BufferSubData<Matrix4x4>(BufferTargetARB.ShaderStorageBuffer, 0, _matrices);
        _gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, 0);
    }

    public void Bind() => _gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, Binding, _buffer);

    public void Dispose() => _gl.DeleteBuffer(_buffer);
}
