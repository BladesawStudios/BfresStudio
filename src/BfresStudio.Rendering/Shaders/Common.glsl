// What every fragment shader of the model view shares; it follows the version line.

const vec3 clayColor = vec3(0.70, 0.69, 0.67);

// Where a texture is read for a point of the shape's coordinates, laid on through its matrix.
vec2 laidOn(vec2 coordinate, mat3x2 through)
{
    return through * vec3(coordinate, 1.0);
}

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

// The sRGB curve undone: what a colour's values on screen are as light.
vec3 asLight(vec3 screen)
{
    return mix(screen / 12.92, pow((screen + 0.055) / 1.055, vec3(2.4)), step(0.04045, screen));
}

vec3 toScreen(vec3 light)
{
    return mix(light * 12.92, 1.055 * pow(light, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, light));
}

// The share of a surface's step back that counts toward an edge: all of it from about twelve units further along the view for each unit to the side.
const float stepShare = 0.083776;

// How steeply a point steps back from another, as the distance it lies further along the view for each unit it lies to the side.
float steepness(vec3 from, vec3 to, vec3 toEye)
{
    vec3 apart = to - from;
    float along = dot(apart, -toEye);
    return along / max(length(apart + toEye * along), 0.000001);
}
