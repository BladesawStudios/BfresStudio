using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the skeleton of the opened model as Blender does: each bone a translucent, shaded octahedron from its parent's joint to its own with crisp edges, and a round dot at every joint.</summary>
/// <remarks>
/// <see cref="Load"/> builds four vertex lists for every model of a document (faces, edges, joints, links), into the same buffers each time, so a skeleton that moves is loaded again every frame; a frame is a few draw calls. The bones are drawn twice: faint without a depth test, so
/// the ones inside the body still show, and then at full strength with it, so the ones in front of the surface read clearly. The selected bone is drawn last in orange, over everything. In the
/// shaded mode the game renderer's picture has no depth here, so there every bone is at full strength. A root bone has no parent to span and shows as its joint dot.
/// </remarks>
public sealed unsafe class SkeletonPass : IDisposable
{
    private const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in float shade;
        uniform mat4 viewProjection;
        uniform float pointSize;
        out float lightness;
        void main()
        {
            lightness = shade;
            gl_PointSize = pointSize;
            gl_Position = viewProjection * vec4(position, 1.0);
        }
        """;

    private const string Fragment = """
        #version 430 core
        in float lightness;
        uniform vec4 tint;
        uniform float round;
        out vec4 color;
        void main()
        {
            if (round > 0.5)
            {
                vec2 c = gl_PointCoord * 2.0 - 1.0;
                float d = dot(c, c);
                if (d > 1.0) discard;
                // A lighter core and a darker rim give the dot some volume.
                color = vec4(mix(tint.rgb * 1.25, tint.rgb * 0.7, smoothstep(0.35, 1.0, d)), tint.a);
                return;
            }

            color = vec4(tint.rgb * lightness, tint.a);
        }
        """;

    private static readonly Vector3 Blue = new(0.50f, 0.74f, 0.98f), Orange = new(1f, 0.62f, 0.18f);

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly Dictionary<(int Model, int Bone), (int Face, int Edge, int Joint)> _ranges = [];
    private (uint Vao, uint Buffer) _faces, _edges, _joints, _links;
    private int _faceCount, _edgeCount, _jointCount, _linkCount;

    public SkeletonPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "skeleton", Vertex, Fragment);
    }

    private const int FaceVertices = 24, EdgeVertices = 24;

    public void Load(ModelDocument? document, IReadOnlySet<BoneSelection>? hiddenBones = null)
    {
        _ranges.Clear();
        _faceCount = _edgeCount = _jointCount = _linkCount = 0;
        if (document is null) return;
        List<float> faces = [], edges = [], joints = [], links = [];
        float longest = ScenePicker.MaxBoneLength(document);
        for (int m = 0; m < document.Models.Count; m++)
        {
            IReadOnlyList<BoneData> bones = document.Models[m].Skeleton;
            SkeletonLayout.Result layout = SkeletonLayout.Build(bones, longest);
            for (int i = 0; i < bones.Count; i++)
            {
                int joint = joints.Count / 4;
                // A bone marked invisible is left out of the picture; it can still be picked in the outliner.
                if (!bones[i].Visible || hiddenBones?.Contains(new BoneSelection(m, i)) == true)
                {
                    _ranges[(m, i)] = (-1, -1, -1);
                    continue;
                }

                Vertex4(joints, bones[i].Head, 1f);
                SkeletonLayout.Segment s = layout.Segments[i];
                if (!s.Drawn)
                {
                    _ranges[(m, i)] = (-1, -1, joint);
                    continue;
                }

                _ranges[(m, i)] = (faces.Count / 4, edges.Count / 4, joint);
                Bone(faces, edges, s.Head, s.Tail, longest);
            }

            foreach ((int parent, int child) in layout.Links)
                if (bones[parent].Visible && bones[child].Visible && hiddenBones?.Contains(new BoneSelection(m, parent)) != true && hiddenBones?.Contains(new BoneSelection(m, child)) != true) Segment(links, bones[parent].Head, bones[child].Head);
        }

        _linkCount = links.Count / 4;
        _faceCount = faces.Count / 4;
        _edgeCount = edges.Count / 4;
        _jointCount = joints.Count / 4;
        Upload(ref _links, links);
        Upload(ref _faces, faces);
        Upload(ref _edges, edges);
        Upload(ref _joints, joints);
    }

    public void Draw(in Matrix4x4 viewProjection, ViewportSettings settings, BoneSelection? selected)
    {
        if (!settings.ShowSkeleton || _jointCount == 0) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.Enable(EnableCap.ProgramPointSize);
        _gl.DepthMask(false);

        // Faint behind the surface, then full in front of it.
        _gl.Disable(EnableCap.DepthTest);
        Everything(Blue, 0.05f, 0.30f, 0.30f);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        Everything(Blue, 0.30f, 0.95f, 1f);

        if (selected is { } s && _ranges.TryGetValue((s.Model, s.Bone), out var range))
        {
            _gl.Disable(EnableCap.DepthTest);
            if (range.Face >= 0)
            {
                Draw(_faces.Vao, PrimitiveType.Triangles, Orange, 0.55f, range.Face, FaceVertices, 0f, false);
                Draw(_edges.Vao, PrimitiveType.Lines, Orange * 1.15f, 1f, range.Edge, EdgeVertices, 0f, false);
            }

            if (range.Joint >= 0) Draw(_joints.Vao, PrimitiveType.Points, Orange, 1f, range.Joint, 1, 10f, true);
        }

        _gl.DepthMask(true);
        _gl.Disable(EnableCap.ProgramPointSize);
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Less);
    }

    public void Dispose()
    {
        foreach (var (vao, buffer) in new[] { _faces, _edges, _joints, _links })
        {
            if (vao != 0) _gl.DeleteVertexArray(vao);
            if (buffer != 0) _gl.DeleteBuffer(buffer);
        }

        _faces = _edges = _joints = _links = default;
        _program.Dispose();
    }

    private void Everything(Vector3 color, float faceAlpha, float edgeAlpha, float jointAlpha)
    {
        Draw(_links.Vao, PrimitiveType.Lines, color * 0.8f, faceAlpha * 1.6f, 0, _linkCount, 0f, false);
        Draw(_faces.Vao, PrimitiveType.Triangles, color, faceAlpha, 0, _faceCount, 0f, false);
        Draw(_edges.Vao, PrimitiveType.Lines, color * 1.1f, edgeAlpha, 0, _edgeCount, 0f, false);
        Draw(_joints.Vao, PrimitiveType.Points, color, jointAlpha, 0, _jointCount, 4f, true);
    }

    private void Draw(uint vao, PrimitiveType primitive, Vector3 color, float alpha, int first, int count, float pointSize, bool round)
    {
        if (count == 0) return;
        _program.Set("tint", new Vector4(color, alpha));
        _program.Set("pointSize", pointSize);
        _program.Set("round", round ? 1f : 0f);
        _gl.BindVertexArray(vao);
        _gl.DrawArrays(primitive, first, (uint)count);
        _gl.BindVertexArray(0);
    }

    // An octahedron from the head to the tail: a square of four corners near the head, a face from each side of the square to each end, and the edges of those faces. The faces alternate in
    // lightness so the form reads.
    private static void Bone(List<float> faces, List<float> edges, Vector3 head, Vector3 tail, float longest)
    {
        Vector3 axis = tail - head;
        float length = axis.Length();
        axis /= length;
        Vector3 reference = MathF.Abs(axis.Y) < 0.95f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 a = Vector3.Normalize(Vector3.Cross(axis, reference)), b = Vector3.Cross(axis, a);
        float radius = MathF.Min(length * 0.1f, longest * 0.02f);
        Vector3 waist = head + axis * length * 0.14f;
        Vector3[] corners = [waist + a * radius, waist + b * radius, waist - a * radius, waist - b * radius];
        for (int i = 0; i < 4; i++)
        {
            Vector3 c = corners[i], n = corners[(i + 1) % 4];
            float light = i % 2 == 0 ? 1f : 0.78f;
            Triangle(faces, head, c, n, light * 0.62f);
            Triangle(faces, tail, n, c, light);
            Segment(edges, head, c);
            Segment(edges, c, tail);
            Segment(edges, c, n);
        }
    }

    private static void Triangle(List<float> list, Vector3 p, Vector3 q, Vector3 r, float shade)
    {
        Vertex4(list, p, shade);
        Vertex4(list, q, shade);
        Vertex4(list, r, shade);
    }

    private static void Segment(List<float> list, Vector3 from, Vector3 to)
    {
        Vertex4(list, from, 1f);
        Vertex4(list, to, 1f);
    }

    private static void Vertex4(List<float> list, Vector3 position, float shade) => list.AddRange([position.X, position.Y, position.Z, shade]);

    private void Upload(ref (uint Vao, uint Buffer) list, List<float> data)
    {
        if (data.Count == 0) return;
        if (list.Vao == 0)
        {
            list = (_gl.GenVertexArray(), _gl.GenBuffer());
            _gl.BindVertexArray(list.Vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, list.Buffer);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 4 * sizeof(float), (void*)0);
            _gl.EnableVertexAttribArray(1);
            _gl.VertexAttribPointer(1, 1, VertexAttribPointerType.Float, false, 4 * sizeof(float), (void*)(3 * sizeof(float)));
            _gl.BindVertexArray(0);
        }

        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, list.Buffer);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, CollectionsMarshal.AsSpan(data), BufferUsageARB.DynamicDraw);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
    }
}
