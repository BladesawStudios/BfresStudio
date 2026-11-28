// Tears of the Kingdom, approximated: sun and shade cut by a hard edge, sky and ground ambient, highlights in steps whose strength and tightness follow the shine mask, and glow.

in vec3 worldNormal;
in vec3 worldPosition;
in vec2 texCoord;
in vec2 secondCoord;

uniform vec3 eye;
uniform int alphaFunction;
uniform float alphaReference;

uniform sampler2D albedoMap;
uniform sampler2D normalMap;
uniform sampler2D specularMap;
uniform sampler2D metalMap;
uniform sampler2D opacityMap;
uniform sampler2D glowMap;

// 0 or 1: which set of uvs each texture is laid on by.
uniform float albedoUv;
uniform float normalUv;
uniform float specularUv;
uniform float metalUv;
uniform float opacityUv;
uniform float glowUv;

// 1 when the material has the texture. A scalar is its masked channel plus its base: the mask is zero without a texture, the base zero with one.
uniform float hasAlbedo;
uniform float hasNormal;
uniform vec4 specularMask;
uniform float specularBase;
uniform vec4 metalMask;
uniform vec4 opacityMask;
uniform float opacityBase;
// Black for a surface that does not glow.
uniform vec3 glowTint;

out vec4 color;

// Sun and sky add up to just under full light, so that white cloth keeps its folds.
const vec3 sunColor = vec3(0.50, 0.47, 0.42);
const vec3 skyColor = vec3(0.34, 0.39, 0.51);
const vec3 groundColor = vec3(0.24, 0.21, 0.19);
const float glowStrength = 1.6;

vec2 on(float set)
{
    return mix(texCoord, secondCoord, set);
}

// A highlight on what is not metal brightens the colour itself, pale colours the most, and washes it toward white.
vec3 brightened(vec3 base, float amount)
{
    float high = max(base.r, max(base.g, base.b));
    if (high <= 0.0) return base;
    float pale = min(base.r, min(base.g, base.b)) / high;
    float raised = min(high + amount * pow(high, 0.6) * (1.0 + 3.0 * pale), 1.0);
    return mix(base, vec3(high), amount) * (raised / high);
}

void main()
{
    vec3 toEye = normalize(eye - worldPosition);
    vec3 n = normalize(worldNormal);
    if (dot(n, toEye) < 0.0) n = -n;
    // Everything that needs screen derivatives is read before a pixel can be dropped.
    vec4 sampled = texture(albedoMap, on(albedoUv));
    float shine = dot(texture(specularMap, on(specularUv)), specularMask) + specularBase;
    float metal = smoothstep(0.35, 0.65, dot(texture(metalMap, on(metalUv)), metalMask));
    float opacity = dot(texture(opacityMap, on(opacityUv)), opacityMask) + opacityBase;
    vec3 glow = texture(glowMap, on(glowUv)).rgb;
    vec2 bumps = on(normalUv);
    if (hasNormal > 0.5) n = bumpedNormal(n, worldPosition, bumps, texture(normalMap, bumps).rg * (255.0 / 127.0) - 128.0 / 127.0);
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;

    // Colour textures hold sRGB values, and the light is added up in linear ones.
    vec3 base = pow(hasAlbedo > 0.5 ? sampled.rgb : clayColor, vec3(2.2));
    // The sun stands above and to one side of the viewer, so that the side looked at is mostly lit and still shows where the shade begins.
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), toEye) + vec3(0.0001, 0.0, 0.0));
    vec3 toSun = normalize(toEye + vec3(0.0, 0.8, 0.0) + right * 0.8);
    float lit = smoothstep(0.06, 0.16, dot(n, toSun));
    vec3 ambient = mix(groundColor, skyColor, n.y * 0.5 + 0.5);

    float half_ = max(dot(n, normalize(toSun + toEye)), 0.0);
    float facing = max(dot(n, toEye), 0.0);
    float gloss = shine * shine;
    // Off metal, a broad highlight and a lit rim are cut into a faint step and a stronger one inside it.
    float soft = (pow(half_, 12.0) + pow(1.0 - facing, 8.0) * lit) * pow(facing, 0.4) * gloss;
    float steps_ = 0.025 * clamp((soft - 0.01) * 50.0, 0.0, 1.0) + 0.06 * clamp((soft - 0.05) * 20.0, 0.0, 1.0);
    // On metal the shine mask also tightens the highlight, which adds up to three suns of light in the metal's own colour.
    float tight = pow(half_, exp(gloss + 3.0));
    float glint = clamp(gloss * (1.6 * clamp((tight - 0.005) * 100.0, 0.0, 1.0) + 2.4 * clamp((tight - 0.14) * 70.0, 0.0, 1.0)), 0.0, 1.0);

    vec3 dielectric = brightened(base, steps_) * (ambient + sunColor * lit);
    vec3 metallic = base * (ambient + sunColor * (lit + 3.0 * glint));
    vec3 total = mix(dielectric, metallic, metal) + pow(glow, vec3(2.2)) * glowTint * glowStrength;

    color = vec4(pow(total, vec3(1.0 / 2.2)), 1.0);
}
