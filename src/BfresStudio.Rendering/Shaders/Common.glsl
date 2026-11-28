// What every fragment shader of the model view shares; it follows the version line.

const vec3 clayColor = vec3(0.70, 0.69, 0.67);

// The material's alpha test: the function numbers are never, less, equal, lequal, greater, notequal, gequal, always (0 is no test).
bool alphaPass(float a, int function, float reference)
{
    return function == 0 || (function == 2 && a < reference) || (function == 3 && abs(a - reference) < 0.002) || (function == 4 && a <= reference)
        || (function == 5 && a > reference) || (function == 6 && abs(a - reference) >= 0.002) || (function == 7 && a >= reference) || function == 8;
}

// Bends a normal by a normal map's X and Y, with the tangents taken from how position and uv change across the screen, so a mesh needs none of its own.
// The normal given must face the viewer. X runs along +u and Y against +v, as the games' tangent frames do.
vec3 bumpedNormal(vec3 n, vec3 position, vec2 uv, vec2 xy)
{
    vec3 dp1 = dFdx(position), dp2 = dFdy(position);
    vec2 duv1 = dFdx(uv), duv2 = dFdy(uv);
    vec3 across = cross(dp2, n), along = cross(n, dp1);
    vec3 tangent = across * duv1.x + along * duv2.x;
    vec3 bitangent = across * duv1.y + along * duv2.y;
    float longest = max(dot(tangent, tangent), dot(bitangent, bitangent));
    if (longest <= 0.0) return n;
    float scale = inversesqrt(longest);
    float z = sqrt(clamp(1.0 - dot(xy, xy), 0.0, 1.0));
    return normalize(tangent * (scale * xy.x) - bitangent * (scale * xy.y) + n * z);
}
