// Tears of the Kingdom, approximated: a still sun cut from shade by a hard edge and by the shadows the model casts on itself, sky and ground ambient, highlights in steps that follow the shine mask, metal that catches the sky,
// the lines painted into the occlusion, glow and the spots an eye catches the light in, all exposed far past white and rolled back into range the way the game's picture is.

in vec3 worldNormal;
in vec3 worldPosition;
in vec2 texCoord;
in vec2 secondCoord;
in vec3 worldTangent;

uniform vec3 eye;
uniform mat4 viewProjection;
uniform int alphaFunction;
uniform float alphaReference;

uniform sampler2D albedoMap;
uniform sampler2D normalMap;
uniform sampler2D specularMap;
uniform sampler2D metalMap;
uniform sampler2D opacityMap;
uniform sampler2D glowMap;
uniform sampler2D glowMaskMap;
uniform sampler2D occlusionMap;
uniform sampler2D dye0Map;
uniform sampler2D dye1Map;
uniform sampler2D dye2Map;

// The sun, and what it sees of the model.
uniform vec3 toSun;
uniform sampler2DShadow shadowMap;
uniform mat4 shadowFromWorld;
uniform float shadowReach;

// 0 or 1: which set of uvs each texture is laid on by.
uniform float albedoUv;
uniform float normalUv;
uniform float specularUv;
uniform float metalUv;
uniform float opacityUv;
uniform float glowUv;
uniform float glowMaskUv;
uniform float occlusionUv;
uniform float dye0Uv;
uniform float dye1Uv;
uniform float dye2Uv;

// The power that makes the albedo texture's values linear, and for it and the glow texture what blue is multiplied by and what is then added.
uniform float albedoGamma;
uniform vec3 albedoBlue;
uniform vec3 glowBlue;

// 1 when the material has the texture. A scalar is its masked channel plus its base: the mask is zero without a texture, the base zero with one.
uniform float hasAlbedo;
uniform float hasNormal;
uniform vec4 specularMask;
uniform float specularBase;
// The powers that narrow the shine's broad highlight and fade it where the surface faces the viewer, and 1 for hair, 0 otherwise.
uniform float shineSpread;
uniform float shineFall;
uniform float hair;
// The grain of the shine: its coordinates, the axis across its stripes with their count as its length, and 0 for a surface with none.
uniform float grainUv;
uniform vec3 grainAxis;
uniform float grainAmount;
uniform vec4 metalMask;
uniform float metalBase;
uniform vec4 opacityMask;
uniform float opacityBase;
// A surface with no occlusion texture is wholly open: the base 1.
uniform vec4 occlusionMask;
uniform float occlusionBase;
// The colour of a surface with no albedo texture, or below zero for clay.
uniform vec3 plainColour;
// The colours the albedo is multiplied by, each as far as its channel and base say.
uniform vec3 dye0Colour;
uniform vec3 dye1Colour;
uniform vec3 dye2Colour;
uniform vec4 dye0Channel;
uniform vec4 dye1Channel;
uniform vec4 dye2Channel;
uniform float dye0Base;
uniform float dye1Base;
uniform float dye2Base;
// Black for a surface that does not glow, and far past white for one that glows hard.
uniform vec3 glowTint;
uniform vec4 glowMaskChannel;
uniform float glowMaskBase;

// The spots of an eye: how much of them shows in shade and in the sun, the two axes its coordinates are measured along from their middle, each as long as they spread, how bright the spots are, and each one's scale and offset.
// A strength of zero is no eye.
uniform vec2 glintShown;
uniform vec2 glintAcross;
uniform vec2 glintDown;
uniform float glintStrength;
uniform vec2 glintFirst;
uniform vec2 glintSecond;

out vec4 color;

// Exposed light, where the rolloff takes 1 to about two thirds of white: the sun is several times what white needs, and the shade well under it.
const vec3 sunColor = vec3(4.05, 3.95, 3.75);
const vec3 skyColor = vec3(0.58, 0.61, 0.68);
const vec3 groundColor = vec3(0.54, 0.51, 0.48);
// Clay takes less light than a texture would, so that it does not wash out.
const float clayShare = 0.4;
const float grainAverage = 0.72;
// The stripes to a pixel at which the grain starts to fade, and at which it is gone.
const vec2 grainFade = vec2(0.25, 0.55);
// How much stronger the colours of mid tones are made, and of the darkest and brightest.
const float midSaturation = 1.17;
const float endSaturation = 0.99;

vec2 on(float set)
{
    return mix(texCoord, secondCoord, set);
}

// What a texture read for its colour holds, where the picture on the card may have had its blue rebuilt.
vec3 held(vec4 sampled, vec3 blue)
{
    return vec3(sampled.rg, sampled.b * blue.x + blue.y);
}

// The surface's own colour in linear values: the albedo texture or the colour standing in for it, with the dyes over it.
vec3 surfaceColour(vec4 sampled)
{
    vec3 plain = plainColour.r >= 0.0 ? plainColour : pow(clayColor, vec3(2.2)) * clayShare;
    // Most colour textures hold sRGB values, and the light is added up in linear ones.
    vec3 own = hasAlbedo > 0.5 ? pow(held(sampled, albedoBlue), vec3(albedoGamma)) : plain;
    vec3 dyed = mix(vec3(1.0), dye0Colour, dot(texture(dye0Map, on(dye0Uv)), dye0Channel) + dye0Base);
    dyed = mix(dyed, dye1Colour, dot(texture(dye1Map, on(dye1Uv)), dye1Channel) + dye1Base);
    dyed = mix(dyed, dye2Colour, dot(texture(dye2Map, on(dye2Uv)), dye2Channel) + dye2Base);
    return own * dyed;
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

// Rolls exposed light off into the range the screen shows. Dim colours keep their hue, bright ones are rolled off channel by channel toward white, and mid tones gain some saturation.
vec3 developed(vec3 light)
{
    float luma = max(dot(light, vec3(0.299, 0.587, 0.114)), 0.0001);
    float kept = (1.0 - exp(-luma)) / luma;
    vec3 rolled = clamp(mix(light * kept, 1.0 - exp(-light), kept * kept), 0.0, 1.0);
    float high = max(rolled.r, max(rolled.g, rolled.b));
    float end = (rolled.r + rolled.g + rolled.b) * (2.0 / 3.0) - 1.0;
    return clamp(high + (rolled - high) * mix(endSaturation, midSaturation, 1.0 - end * end), 0.0, 1.0);
}

vec3 toScreen(vec3 light)
{
    return mix(light * 12.92, 1.055 * pow(light, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, light));
}

// A hard cel step from 0 to 1 where the value passes `at`. Only the one pixel the edge crosses is mixed, so that the edge does not break into stairs.
float cut(float value, float at)
{
    return clamp((value - at) / max(fwidth(value), 0.00001) + 0.5, 0.0, 1.0);
}

// 0 where another part of the model stands between the point and the sun, 1 where none does.
float sunReaches(vec3 position, vec3 shape)
{
    // The point is looked up a little off its surface and toward the sun, so that the surface does not shade itself.
    vec3 at = (shadowFromWorld * vec4(position + (shape + toSun) * (1.75 * shadowReach), 1.0)).xyz * 0.5 + 0.5;
    vec2 texel = 1.0 / vec2(textureSize(shadowMap, 0));
    // Four by four looks, the middle ones counting double, round off the stairs of the sun's picture before the edge is cut out of them.
    float open = 0.0;
    for (int x = 0; x < 4; x++)
        for (int y = 0; y < 4; y++)
        {
            float share = (x == 1 || x == 2 ? 2.0 : 1.0) * (y == 1 || y == 2 ? 2.0 : 1.0);
            open += share * texture(shadowMap, vec3(at.xy + (vec2(x, y) - 1.5) * texel, at.z));
        }
    return cut(open / 36.0, 0.5);
}

// The share of the sun the occlusion lets through: none up to half, all from about three quarters, in the game's few steps between. Each step is mixed over the one pixel it crosses.
float painted(float held)
{
    float level = clamp(held * 2.0 - 1.0, 0.0, 1.0) * (255.0 / 32.0);
    float nearest = floor(level + 0.5);
    return clamp((nearest - 1.0 + cut(level, nearest)) / 3.5, 0.0, 1.0);
}

// The share of the shine one point of the grain lets through: two sets of soft stripes at slightly different spacings, which beat into strokes of uneven weight.
// As the stripes get finer on screen they fade to their average, as the game's do with distance, well before they could shimmer.
float grain(float across, float perPixel)
{
    vec2 off = fract(vec2(across, across * 0.7)) - 0.5;
    vec2 dome = 1.0 - off * off;
    float fine = dome.x * dome.x * dome.y * dome.y;
    return mix(fine, grainAverage, smoothstep(grainFade.x, grainFade.y, perPixel));
}

// Off metal, the shine mask times a broad highlight and a glancing sheen is weakened with distance and cut into a faint step and a stronger one inside it, so strokes painted into the mask come out as lines.
float shineSteps(vec3 n, vec3 toEye, float shine, float open, float dist)
{
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    float broad = max(dot(n, normalize(toSun + 0.3 * toEye)), 0.0);
    float soft = (open * pow(facing, 8.0) + pow(broad, shineSpread)) * pow(1.0 - facing, shineFall) * shine * shine / (1.0 + 0.08 * dist);
    return 0.05 * clamp((soft - 0.01) * 50.0, 0.0, 1.0) + 0.12 * clamp((soft - 0.05) * 20.0, 0.0, 1.0);
}

// Hair catches a highlight along its strands from the mesh tangent, squared by how directly the surface faces the viewer.
float hairHighlight(vec3 n, vec3 toEye)
{
    vec3 t = length(worldTangent) > 0.0 ? normalize(worldTangent) : vec3(1.0, 0.0, 0.0);
    vec3 x = normalize(-200.0 * toSun - toEye);
    vec3 r = reflect(-toEye, n);
    float tx = dot(t, x);
    float tr = dot(t, r);
    float kajiya = clamp(sqrt(max(1.0 - tx * tx, 0.0)) * sqrt(max(1.0 - tr * tr, 0.0)) - tx * tr, 0.0, 1.0);
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    return pow(kajiya, 60.0) * facing * facing;
}

// Hair lighting adds two hard steps: a broad base step and a strand highlight step that fades out on pale colours.
float hairSteps(vec3 n, vec3 toEye, vec3 base, float shine, float lit)
{
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    float ndh = max(dot(n, normalize(toSun + toEye)), 0.0);
    float broad = lit * pow(facing, 8.0) + pow(ndh, 6.0);
    float s = broad * shine * shine;
    float highlight = hairHighlight(n, toEye);
    float high = max(base.r, max(base.g, base.b));
    float low = min(base.r, min(base.g, base.b));
    float pale = high > 0.0 ? low / high : 0.0;
    float fade07 = clamp(high * 1.9 + (1.0 - pale) + 0.1, 0.0, 1.0);
    float fade15 = 1.0 - clamp(high * pale * 3.0, 0.0, 1.0);
    return 0.07 * clamp((s - 0.14) * 70.0, 0.0, 1.0) * fade07 + 0.15 * clamp((s * highlight - 0.14) * 70.0, 0.0, 1.0) * fade15;
}

// Metal catches the sky: where it mirrors the line of sight steeply upward it takes up to four more suns of light in its own colour, in two steps. All but the dullest metal takes the whole of it.
float metalSky(vec3 n, vec3 toEye, float shine)
{
    float upward = reflect(-toEye, n).y;
    return clamp(shine * 3.0, 0.0, 1.0) * (1.5 * cut(upward, 0.75) + 2.5 * cut(upward, 0.87));
}

// One spot of an eye: faint at its rim around a brighter middle.
float spot(vec2 at, vec2 aim, vec2 shape)
{
    vec2 off = at * shape.x + aim * shape.y;
    float inside = clamp(1.0 - dot(off, off), 0.0, 1.0);
    return clamp(0.2 * inside + 0.3 * clamp((inside - 0.666667) * 12.0, 0.0, 1.0), 0.0, 1.0);
}

// The spots stay on the side of the eye the viewer sees the sun on, and above or below its middle however high the sun is.
float glints()
{
    if (glintStrength <= 0.0) return 0.0;
    // The first two rows of the view's matrix point to the viewer's right and up.
    vec3 right = normalize(vec3(viewProjection[0][0], viewProjection[1][0], viewProjection[2][0]));
    vec3 up = normalize(vec3(viewProjection[0][1], viewProjection[1][1], viewProjection[2][1]));
    vec2 seen = vec2(dot(toSun, right), dot(toSun, up));
    seen /= max(length(seen), 0.0001);
    vec2 aim = vec2(-seen.x, abs(seen.y));
    vec2 from = texCoord - 0.5;
    vec2 at = 2.0 * vec2(dot(from, glintAcross), dot(from, glintDown));
    return glintStrength * (spot(at, aim, glintFirst) + spot(at, aim, glintSecond));
}

void main()
{
    vec3 toEye = normalize(eye - worldPosition);
    // The sun goes by the normal the file gives, also on a face seen from behind; highlights go by the one turned to the viewer.
    vec3 shape = normalize(worldNormal);
    vec3 n = dot(shape, toEye) < 0.0 ? -shape : shape;
    vec4 sampled = texture(albedoMap, on(albedoUv));
    float shine = dot(texture(specularMap, on(specularUv)), specularMask) + specularBase;
    float metal = smoothstep(0.35, 0.65, dot(texture(metalMap, on(metalUv)), metalMask) + metalBase);
    float opacity = dot(texture(opacityMap, on(opacityUv)), opacityMask) + opacityBase;
    // The game takes what an emission texture holds as linear light.
    vec3 glow = held(texture(glowMap, on(glowUv)), glowBlue) * (dot(texture(glowMaskMap, on(glowMaskUv)), glowMaskChannel) + glowMaskBase);
    vec3 base = surfaceColour(sampled);
    float across = dot(on(grainUv), grainAxis.xy);
    shine *= mix(1.0, grain(across, fwidth(across)), grainAmount);
    vec2 bumps = on(normalUv);
    if (hasNormal > 0.5) n = bumpedNormal(n, worldPosition, bumps, texture(normalMap, bumps).rg * (255.0 / 127.0) - 128.0 / 127.0);

    // Where the shape turns from the sun its normal draws the line; the picture from the sun adds what other parts cast.
    float reached = sunReaches(worldPosition, shape);
    float lit = reached * cut(dot(shape, toSun), -0.08);
    float open = painted(dot(texture(occlusionMap, on(occlusionUv)), occlusionMask) + occlusionBase);
    vec3 ambient = mix(groundColor, skyColor, n.y * 0.5 + 0.5) * min(open + 0.8, 1.0);

    // The rolloff brightens a half lit pixel almost to a lit one, so a pixel on the cel edge is given less of the sun than its share of the edge.
    float sun = lit * lit * open;
    float spec = mix(shineSteps(n, toEye, shine, lit * open, length(eye - worldPosition)), hairSteps(n, toEye, base, shine, lit * open), hair);
    vec3 dielectric = brightened(base, spec) * (ambient + sunColor * sun);
    vec3 metallic = base * (ambient + sunColor * (sun + metalSky(n, toEye, shine) * open));
    vec3 total = mix(dielectric, metallic, metal) + glow * glowTint;

    // Dropped last: the cel steps above take screen derivatives too.
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;
    // The spots are laid over the exposed picture.
    color = vec4(toScreen(developed(total) + glints() * mix(glintShown.x, glintShown.y, lit)), 1.0);
}
