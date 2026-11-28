// The picture of the sun, half as fine as the surfaces seen, as the game's is: in red how much of the sun reaches each, and in green less than 1 where the surface steps back steeply the way it faces on screen.
// With no step it works both out; with one it smooths the picture before it along that step, leaving out pixels far in front or behind.

uniform sampler2D positions;
uniform sampler2D normals;
uniform sampler2DShadow shadowMap;
uniform sampler2D previous;
uniform mat4 shadowFromWorld;
uniform float shadowReach;
uniform vec3 toSun;
uniform mat4 viewProjection;
uniform vec3 eye;
uniform int acrossStep;
uniform int downStep;

out vec4 color;

// Where round a point the looks into the shadow map land, as shares of how far they reach.
const vec2 shadowDisc[16] = vec2[16](
    vec2(-0.942, -0.399), vec2(0.946, -0.769), vec2(-0.094, -0.929), vec2(0.345, 0.294), vec2(-0.916, 0.458), vec2(-0.815, -0.879), vec2(-0.383, 0.277), vec2(0.975, 0.756),
    vec2(0.443, -0.975), vec2(0.537, -0.474), vec2(-0.265, -0.419), vec2(0.792, 0.191), vec2(-0.242, 0.997), vec2(-0.814, 0.914), vec2(0.200, 0.786), vec2(0.144, -0.141));

// 1 where nothing stands between the point and the sun. The point is moved off the surface by a texel of the shadow map, further the more the sun grazes it, and looked for at a disc of places three texels wide.
float sunReaches(vec3 position, vec3 normal)
{
    float texel = 0.5 * shadowReach;
    float facing = dot(normal, toSun);
    float grazing = 2.8 * pow(1.0 - clamp(abs(facing), 0.0, 1.0), 2.0);
    vec3 moved = position + normal * texel + (normal - toSun * facing) * (texel * grazing) + toSun * 0.0015;
    vec3 at = (shadowFromWorld * vec4(moved, 1.0)).xyz * 0.5 + 0.5;
    vec2 reach = 3.0 / vec2(textureSize(shadowMap, 0));
    float open = 0.0;
    for (int i = 0; i < 16; i++) open += texture(shadowMap, vec3(at.xy + shadowDisc[i] * reach, at.z));
    return open / 16.0;
}

// The pixel of the seen surfaces that a pixel of this picture stands for.
ivec2 own(ivec2 at)
{
    return clamp(at * 2, ivec2(0), textureSize(positions, 0) - 1);
}

// How far along the view the surface a pixel stands for lies, and endlessly far where nothing is seen.
float depthAt(ivec2 at)
{
    vec4 position = texelFetch(positions, own(at), 0);
    return position.w == 0.0 ? 1e30 : (viewProjection * vec4(position.xyz, 1.0)).w;
}

// Looks one or two pixels of the seen surfaces to the side, closer by the farther off the surface is.
float grazed(ivec2 from, vec3 position, vec3 normal)
{
    // The first two rows of the view's matrix point to the viewer's right and up.
    vec3 right = normalize(vec3(viewProjection[0][0], viewProjection[1][0], viewProjection[2][0]));
    vec3 upRow = vec3(viewProjection[0][1], viewProjection[1][1], viewProjection[2][1]);
    vec2 away = vec2(dot(normal, right), dot(normal, normalize(upRow)));
    away /= max(length(away), 0.000001);
    float nearness = length(upRow) / (viewProjection * vec4(position, 1.0)).w;
    ivec2 at = clamp(from + ivec2(floor(away * (2.0 * clamp(nearness, 0.0, 1.0)) + 0.5)), ivec2(0), textureSize(positions, 0) - 1);
    vec4 seen = texelFetch(positions, at, 0);
    if (seen.w == 0.0) return 0.0;
    float steep = clamp(steepness(position, seen.xyz, normalize(eye - position)) * stepShare, 0.0, 1.0);
    return 1.0 - steep * steep;
}

// The game's smoothing: a pixel and, between the texels beside it along the step, its two neighbours.
vec2 smoothed(ivec2 at, ivec2 along)
{
    vec2 size = vec2(textureSize(previous, 0));
    float here = depthAt(at);
    float weight = 5.0 / 17.0;
    vec2 sum = weight * texelFetch(previous, at, 0).rg;
    for (int side = -1; side <= 1; side += 2)
    {
        if (abs(depthAt(at + along * side) - here) > 0.08 * here) continue;
        sum += 6.0 / 17.0 * texture(previous, (vec2(at) + 0.5 + vec2(along * side) * 1.3636) / size).rg;
        weight += 6.0 / 17.0;
    }
    return sum / weight;
}

void main()
{
    ivec2 at = ivec2(gl_FragCoord.xy), along = ivec2(acrossStep, downStep);
    if (along != ivec2(0))
    {
        color = vec4(smoothed(at, along), 0.0, 1.0);
        return;
    }

    ivec2 from = own(at);
    vec4 position = texelFetch(positions, from, 0);
    vec3 normal = texelFetch(normals, from, 0).xyz;
    color = position.w == 0.0 ? vec4(1.0) : vec4(sunReaches(position.xyz, normal), grazed(from, position.xyz, normal), 0.0, 1.0);
}
