using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>An infinite floor grid on the XZ plane with the X and Z axes marked, drawn analytically per pixel.</summary>
/// <remarks>
/// Each pixel intersects its view ray with the plane Y = 0 and measures its distance to the nearest line of three nested spacings (powers of ten), with line widths taken from the
/// screen-space derivative so they stay one pixel wide at any zoom. The spacings follow the camera distance and fade into each other, so the grid never goes dense or empty. The
/// pixel's real depth is written, so models drawn later are hidden or revealed by the floor correctly. The X axis is red and the Z axis blue.
/// </remarks>
public sealed class GridPass : FullscreenPass
{
    private const string Fragment = """
        #version 430 core
        in vec3 nearPoint;
        in vec3 farPoint;
        uniform mat4 viewProjection;
        uniform vec3 eye;
        uniform float level;
        uniform float blend;
        uniform float showGrid;
        uniform float showAxes;
        out vec4 color;

        float lines(vec2 coord, float cell)
        {
            vec2 c = coord / cell;
            vec2 width = max(fwidth(c), vec2(1e-6));
            vec2 g = abs(fract(c - 0.5) - 0.5) / width;
            return 1.0 - min(min(g.x, g.y), 1.0);
        }

        float axis(float distanceToAxis, float pixel)
        {
            return 1.0 - clamp(abs(distanceToAxis) / max(pixel, 1e-6) - 0.6, 0.0, 1.0);
        }

        void main()
        {
            float t = -nearPoint.y / (farPoint.y - nearPoint.y);
            if (t <= 0.0) discard;
            vec3 p = nearPoint + t * (farPoint - nearPoint);
            vec4 clip = viewProjection * vec4(p, 1.0);
            gl_FragDepth = clip.z / clip.w * 0.5 + 0.5;

            vec3 ray = normalize(farPoint - nearPoint);
            float grazing = smoothstep(0.0, 0.12, abs(ray.y));
            float cell = pow(10.0, level);
            float fade = 1.0 - smoothstep(cell * 30.0, cell * 120.0, length(p - eye));

            float a0 = lines(p.xz, cell) * 0.16 * (1.0 - blend);
            float a1 = lines(p.xz, cell * 10.0) * (0.16 + 0.14 * (1.0 - blend));
            float a2 = lines(p.xz, cell * 100.0) * 0.30 * blend;
            float gridAlpha = max(a0, max(a1, a2)) * fade * grazing * showGrid;

            vec2 pixel = fwidth(p.xz);
            float xAxis = axis(p.z, pixel.y) * fade * showAxes;
            float zAxis = axis(p.x, pixel.x) * fade * showAxes;
            vec3 rgb = vec3(0.75);
            float alpha = gridAlpha;
            if (xAxis > 0.0) { rgb = mix(rgb, vec3(0.84, 0.27, 0.30), xAxis); alpha = max(alpha, xAxis * 0.85 * grazing); }
            if (zAxis > 0.0) { rgb = mix(rgb, vec3(0.30, 0.50, 0.90), zAxis); alpha = max(alpha, zAxis * 0.85 * grazing); }
            if (alpha <= 0.002) discard;
            color = vec4(rgb, alpha);
        }
        """;

    private readonly GL _gl;

    public GridPass(GL gl) : base(gl, "viewport grid", Fragment) => _gl = gl;

    public void Draw(OrbitCamera camera, in Matrix4x4 viewProjection, ViewportSettings settings)
    {
        if (!settings.ShowGrid && !settings.ShowAxes) return;
        Bind(viewProjection);
        // The spacing is a power of ten chosen from the distance; the fractional part says how far the view is into the next one.
        float scale = MathF.Log10(MathF.Max(camera.Distance * 0.25f, 1e-4f));
        float level = MathF.Floor(scale);
        Program.Set("eye", camera.Eye);
        Program.Set("level", level);
        Program.Set("blend", scale - level);
        Program.Set("showGrid", settings.ShowGrid ? 1f : 0f);
        Program.Set("showAxes", settings.ShowAxes ? 1f : 0f);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        DrawTriangle();
        _gl.Disable(EnableCap.Blend);
    }
}
