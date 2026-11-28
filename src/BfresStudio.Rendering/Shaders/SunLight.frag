#version 430 core
// How much of the sun reaches the surface seen in each pixel. With no step it looks into the shadow map; with one it smooths the picture before it along that step, over pixels of the same surface.

uniform sampler2D positions;
uniform sampler2D normals;
uniform sampler2DShadow shadowMap;
uniform sampler2D previous;
uniform mat4 shadowFromWorld;
uniform float shadowReach;
uniform vec3 toSun;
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

// A pixel and its two neighbours along the step, each neighbour counting less the further it lies off the pixel's surface, measured against how far apart the two are.
float smoothed(ivec2 at, ivec2 along, vec3 position, vec3 normal)
{
    float sum = 2.0 * texelFetch(previous, at, 0).r, weight = 2.0;
    for (int side = -1; side <= 1; side += 2)
    {
        ivec2 beside = clamp(at + along * side, ivec2(0), textureSize(previous, 0) - 1);
        vec4 other = texelFetch(positions, beside, 0);
        vec3 apart = other.xyz - position;
        float share = other.w * clamp(1.0 - 2.0 * abs(dot(apart, normal)) / max(length(apart), 0.000001), 0.0, 1.0);
        sum += share * texelFetch(previous, beside, 0).r;
        weight += share;
    }
    return sum / weight;
}

void main()
{
    ivec2 at = ivec2(gl_FragCoord.xy), along = ivec2(acrossStep, downStep);
    vec4 position = texelFetch(positions, at, 0);
    vec3 normal = texelFetch(normals, at, 0).xyz;
    float light = position.w == 0.0 ? 1.0 : along == ivec2(0) ? sunReaches(position.xyz, normal) : smoothed(at, along, position.xyz, normal);
    color = vec4(light);
}
