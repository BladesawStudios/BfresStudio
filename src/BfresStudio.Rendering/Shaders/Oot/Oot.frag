// Ocarina of Time (Switch 2), approximated: a physically based surface under a sun, a fill and a rim light that follow the viewer, a sky and ground around it, and a filmic curve.

in vec3 worldNormal;
in vec3 worldPosition;
in vec2 texCoord;
in vec2 secondCoord;

uniform vec3 eye;
uniform int alphaFunction;
uniform float alphaReference;

uniform sampler2D albedoMap;
uniform sampler2D overlayMap;
uniform sampler2D coverMap;
uniform sampler2D normalMap;
uniform sampler2D detailMap;
uniform sampler2D roughnessMap;
uniform sampler2D metalMap;
uniform sampler2D occlusionMap;
uniform sampler2D creviceMap;
uniform sampler2D opacityMap;
uniform sampler2D glowMap;

// 0 or 1: which set of uvs each texture is laid on by, and the matrix they then go through.
uniform float albedoUv, overlayUv, coverUv, normalUv, detailUv, roughnessUv, metalUv, occlusionUv, creviceUv, opacityUv, glowUv;
uniform mat3x2 albedoTransform, overlayTransform, coverTransform, normalTransform, detailTransform, roughnessTransform, metalTransform, occlusionTransform, creviceTransform, opacityTransform, glowTransform;

uniform float hasAlbedo;
uniform float hasNormal;
uniform float hasDetail;
uniform vec3 plainColour;
// Empty for a surface with nothing laid over its colour.
uniform vec4 coverChannel;
// A single value is the texture's masked channel plus its base.
uniform vec4 roughnessChannel, metalChannel, occlusionChannel, creviceChannel, opacityChannel;
uniform float roughnessBase, metalBase, occlusionBase, creviceBase, opacityBase;
// Black for a surface that does not glow, or lets no light into itself.
uniform vec3 glowTint;
uniform vec3 scatter;
uniform float sheenPower;
uniform float sheenScale;
uniform int seeThrough;
uniform int additive;

out vec4 color;

const float PI = 3.14159265;
const vec3 sunLight = vec3(1.00, 0.93, 0.82) * 2.5;
const vec3 fillLight = vec3(0.75, 0.82, 1.00) * 0.45;
const vec3 rimLight = vec3(0.45, 0.75, 1.00) * 0.9;
const vec3 skyLight = vec3(0.36, 0.45, 0.60);
const vec3 groundLight = vec3(0.23, 0.19, 0.15);
const float exposure = 0.9;
const float glowStrength = 1.5;

vec2 on(float set, mat3x2 through)
{
    return laidOn(mix(texCoord, secondCoord, set), through);
}

float value(sampler2D map, vec2 at, vec4 channel, float base)
{
    return dot(texture(map, at), channel) + base;
}

// The highlight of one light on a surface of a roughness: GGX for the shape, Schlick for shadowing and Fresnel.
vec3 highlight(vec3 n, vec3 toEye, vec3 toLight, float roughness, vec3 f0)
{
    vec3 middle = normalize(toLight + toEye);
    float nl = max(dot(n, toLight), 0.0), nv = max(dot(n, toEye), 0.0001);
    float nh = max(dot(n, middle), 0.0), vh = max(dot(toEye, middle), 0.0);
    float spread = roughness * roughness * roughness * roughness;
    float peak = nh * nh * (spread - 1.0) + 1.0;
    float shape = spread / (PI * peak * peak);
    float k = (roughness + 1.0) * (roughness + 1.0) / 8.0;
    float shadowing = 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
    vec3 fresnel = f0 + (clamp(f0.g * 50.0, 0.0, 1.0) - f0) * exp2((-5.55473 * vh - 6.98316) * vh);
    return fresnel * (shape * shadowing);
}

// How much of its surroundings a surface mirrors, from how rough it is and how aslant it is seen.
vec3 mirrored(vec3 f0, float roughness, float nv)
{
    vec4 bent = roughness * vec4(-1.0, -0.0275, -0.572, 0.022) + vec4(1.0, 0.0425, 1.04, -0.04);
    float edge = min(bent.x * bent.x, exp2(-9.28 * nv)) * bent.x + bent.y;
    vec2 scale = vec2(-1.04, 1.04) * edge + bent.zw;
    return max(f0 * scale.x + clamp(f0.g * 50.0, 0.0, 1.0) * scale.y, vec3(0.0));
}

vec3 filmic(vec3 x)
{
    return clamp(x * (2.51 * x + 0.03) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
}

void main()
{
    vec3 toEye = normalize(eye - worldPosition);
    vec3 n = normalize(worldNormal);
    if (dot(n, toEye) < 0.0) n = -n;
    // Everything that needs screen derivatives is read before a pixel can be dropped.
    vec3 sampled = texture(albedoMap, on(albedoUv, albedoTransform)).rgb;
    // What is laid over the colour is held at its edge, so that it appears once.
    vec3 over = texture(overlayMap, clamp(on(overlayUv, overlayTransform), 0.002, 0.998)).rgb;
    float covered = clamp(dot(texture(coverMap, clamp(on(coverUv, coverTransform), 0.002, 0.998)), coverChannel), 0.0, 1.0);
    float roughness = clamp(value(roughnessMap, on(roughnessUv, roughnessTransform), roughnessChannel, roughnessBase), 0.08, 1.0);
    float metal = clamp(value(metalMap, on(metalUv, metalTransform), metalChannel, metalBase), 0.0, 1.0);
    float open = value(occlusionMap, on(occlusionUv, occlusionTransform), occlusionChannel, occlusionBase)
        * value(creviceMap, on(creviceUv, creviceTransform), creviceChannel, creviceBase);
    float opacity = value(opacityMap, on(opacityUv, opacityTransform), opacityChannel, opacityBase);
    vec3 glow = texture(glowMap, on(glowUv, glowTransform)).rgb;
    vec2 folds = on(normalUv, normalTransform), weave = on(detailUv, detailTransform);
    vec2 foldXy = texture(normalMap, folds).rg * (255.0 / 127.0) - 128.0 / 127.0;
    vec2 weaveXy = texture(detailMap, weave).rg * (255.0 / 127.0) - 128.0 / 127.0;
    if (hasNormal > 0.5) n = bumpedNormal(n, worldPosition, folds, foldXy);
    if (hasDetail > 0.5) n = bumpedNormal(n, worldPosition, weave, weaveXy * 0.7);
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;

    // Colour textures hold sRGB values, and the light is added up in linear ones.
    vec3 flat_ = plainColour.r < 0.0 ? pow(clayColor, vec3(2.2)) : plainColour;
    vec3 base = hasAlbedo > 0.5 ? pow(mix(sampled, over, covered), vec3(2.2)) : flat_;
    float nv = max(dot(n, toEye), 0.0);
    vec3 f0 = mix(vec3(0.04), base, metal);
    vec3 diffuse = base * (1.0 - metal) * (1.0 + (sheenScale - 1.0) * pow(1.0 - nv, max(sheenPower, 0.5)));

    // The lights keep their places around the viewer: the sun above and to one side, the fill to the other, and the rim behind.
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), toEye) + vec3(0.0001, 0.0, 0.0));
    vec3 up = cross(toEye, right);
    vec3 toSun = normalize(toEye * 0.6 + up * 0.7 - right * 0.6);
    vec3 toFill = normalize(toEye * 0.4 + right * 0.9);
    vec3 toRim = normalize(up * 0.5 + right * 0.5 - toEye * 0.75);

    float facing = dot(n, toSun);
    float sunOpen = open * 0.5 + 0.5;
    vec3 sun = sunLight * (max(facing, 0.0) * sunOpen);
    vec3 shine = highlight(n, toEye, toSun, roughness, f0) * sun;
    vec3 total;
    if (additive == 1)
    {
        total = shine;
    }
    else
    {
        vec3 fill = fillLight * (max(dot(n, toFill), 0.0) * open);
        vec3 rim = rimLight * (max(dot(n, toRim), 0.0) * pow(1.0 - nv, 2.0) * open);
        // Light that went into the surface comes out past the edge of the shade, in the scattering colour.
        vec3 through = scatter * sunLight * (0.6 * sunOpen * max(clamp((facing + 0.5) / 1.5, 0.0, 1.0) - max(facing, 0.0), 0.0));
        total = diffuse / PI * (sun + fill + rim + through) + shine + highlight(n, toEye, toFill, roughness, f0) * fill + highlight(n, toEye, toRim, roughness, f0) * rim;

        vec3 around = mix(groundLight, skyLight, n.y * 0.5 + 0.5);
        vec3 ray = reflect(-toEye, n);
        // A smooth surface mirrors the horizon sharply, and a rough one the average of what is around it.
        vec3 seen = mix(groundLight, skyLight * 1.6, smoothstep(-0.05 - roughness, 0.05 + roughness, ray.y));
        total += (diffuse * around + mirrored(f0, roughness, nv) * mix(seen, around, roughness) * 1.3) * open;
    }

    total += pow(glow, vec3(2.2)) * glowTint * glowStrength;
    color = vec4(pow(filmic(total * exposure), vec3(1.0 / 2.2)), seeThrough == 1 ? clamp(opacity, 0.0, 1.0) : 1.0);
}
