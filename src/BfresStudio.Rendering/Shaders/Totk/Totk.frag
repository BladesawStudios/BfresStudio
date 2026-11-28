// Tears of the Kingdom, approximated with the game's own sums: a still sun cut from shade where the shadows the model casts on itself say, ambient that changes down the screen, highlights in steps that follow the shine
// mask and its grain, hair, metal and eyes each lit their own way, the lines painted into the occlusion, the dark edges and pale rims found by how the surfaces seen nearby step back, glow and the spots an eye catches
// the light in, all exposed far past white and rolled back into range the way the game's picture is.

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

// The sun, where the surface seen in each pixel of the view is, and how much of the sun reaches it.
uniform vec3 toSun;
uniform sampler2D seenPositions;
uniform sampler2D sunLight;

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

// 1 where the albedo texture holds sRGB values, 0 where it holds linear ones, and for it and the glow texture what blue is multiplied by and what is then added.
uniform float albedoCurved;
uniform vec3 albedoBlue;
uniform vec3 glowBlue;

// 1 when the material has the texture. A scalar is its masked channel plus its base: the mask is zero without a texture, the base zero with one.
uniform float hasAlbedo;
uniform float hasNormal;
uniform vec4 specularMask;
uniform float specularBase;
// The powers that narrow the shine's broad highlight and fade it where the surface faces the viewer, and 1 for hair and for an eyeball, 0 otherwise.
uniform float shineSpread;
uniform float shineFall;
uniform float hair;
uniform float eyeball;
// How far off the shine still shows: 1 for most materials.
uniform float shineReach;
// The grain of the shine: its coordinates, the axis across its stripes with their count as its length and then where along it they start, and 0 for a surface with none.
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

// The light as the game adds it up: the sun against an ambient that runs from the top of the screen to its bottom, and what the sum is multiplied by to be exposed.
const float sunStrength = 5.0;
const vec3 topAmbient = vec3(0.35);
const vec3 bottomAmbient = vec3(0.3758, 0.3923, 0.3851);
const float exposure = 4.72 / 5.5;
// Clay takes less light than a texture would, so that it does not wash out.
const float clayShare = 0.4;
// How much stronger the colours of mid tones are made, and of the darkest and brightest, and then of all of them.
const float midSaturation = 1.17;
const float endSaturation = 0.99;
const float gradeSaturation = 1.175;
// Where in a pixel the grain and the sun are looked at, so that what is finer than a pixel averages out as it does in the game's larger picture.
const vec2 pixelLooks[4] = vec2[4](vec2(-0.125, -0.375), vec2(0.375, -0.125), vec2(-0.375, 0.125), vec2(0.125, 0.375));

vec2 on(float set)
{
    return mix(texCoord, secondCoord, set);
}

// What a texture read for its colour holds, where the picture on the card may have had its blue rebuilt.
vec3 held(vec4 sampled, vec3 blue)
{
    return vec3(sampled.rg, sampled.b * blue.x + blue.y);
}

// The sRGB curve undone: what a colour texture's values are as light.
vec3 asLight(vec3 held)
{
    return mix(held / 12.92, pow((held + 0.055) / 1.055, vec3(2.4)), step(0.04045, held));
}

// The surface's own colour in linear values: the albedo texture or the colour standing in for it, with the dyes over it.
vec3 surfaceColour(vec4 sampled)
{
    vec3 plain = plainColour.r >= 0.0 ? plainColour : pow(clayColor, vec3(2.2)) * clayShare;
    // Most colour textures hold sRGB values, and the light is added up in linear ones.
    vec3 texel = held(sampled, albedoBlue);
    vec3 own = hasAlbedo > 0.5 ? mix(texel, asLight(texel), albedoCurved) : plain;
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
    float raised = high + amount * pow(high, 0.6) * (1.0 + 3.0 * pale);
    return mix(base, vec3(high), clamp(amount, 0.0, 1.0)) * (raised / high);
}

// Rolls exposed light off into the range the screen shows. Dim colours keep their hue, bright ones are rolled off channel by channel toward white, and colours gain some saturation.
vec3 developed(vec3 light)
{
    float luma = max(dot(light, vec3(0.2989, 0.5866, 0.1144)), 0.0001);
    float lost = 1.0 - exp(-luma);
    vec3 rolled = clamp(mix(light * (lost / luma), 1.0 - exp(-light), lost * lost), 0.0, 1.0);
    float high = max(rolled.r, max(rolled.g, rolled.b));
    float end = (rolled.r + rolled.g + rolled.b) * (2.0 / 3.0) - 1.0;
    vec3 toned = clamp(high + (rolled - high) * mix(endSaturation, midSaturation, 1.0 - end * end), 0.0, 1.0);
    return clamp(mix(vec3(dot(toned, vec3(0.2126, 0.7152, 0.0722))), toned, gradeSaturation), 0.0, 1.0);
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

// The pixel of the view's pictures that shows this point's surface: this one, or, where an outline leaves it to another surface there, the neighbour whose surface is nearest.
ivec2 seenAt(vec3 position)
{
    ivec2 at = ivec2(gl_FragCoord.xy), best = at;
    vec4 seen = texelFetch(seenPositions, at, 0);
    float nearest = seen.w > 0.0 ? distance(seen.xyz, position) : 1e30;
    if (nearest > 2.0 * length(fwidth(position)))
        for (int i = 0; i < 4; i++)
        {
            ivec2 off = i < 2 ? ivec2(i * 2 - 1, 0) : ivec2(0, i * 2 - 5);
            ivec2 beside = clamp(at + off, ivec2(0), textureSize(seenPositions, 0) - 1);
            vec4 other = texelFetch(seenPositions, beside, 0);
            if (other.w > 0.0 && distance(other.xyz, position) < nearest)
            {
                nearest = distance(other.xyz, position);
                best = beside;
            }
        }
    return best;
}

// 1 in the sun and 0 in shade, in one hard step. The view's picture of the sun is smooth, so the step is taken at four places in the pixel, which keeps its edge clean.
float sunCut(ivec2 seen)
{
    vec2 size = vec2(textureSize(sunLight, 0));
    vec2 centre = seen == ivec2(gl_FragCoord.xy) ? gl_FragCoord.xy : vec2(seen) + 0.5;
    float sun = 0.0;
    for (int i = 0; i < 4; i++) sun += 0.25 * clamp((texture(sunLight, (centre + pixelLooks[i]) / size).r - 0.35) * 8.0, 0.0, 1.0);
    return sun;
}

// How steeply the surface seen some pixels away steps back from the one seen at a pixel, as the distance it lies further along the view for each unit it lies to the side. Nothing seen there is endlessly far back.
// Both points come from the view's picture: at the edge of a triangle the shaded point itself can lie off the surface.
float stepsBack(ivec2 from, vec3 toEye, vec2 away)
{
    // A look that goes anywhere at all lands at least a pixel off: the game's pictures are twice as fine.
    vec2 reached = away / clamp(length(away), 0.000001, 1.0);
    ivec2 at = clamp(from + ivec2(floor(reached + 0.5)), ivec2(0), textureSize(seenPositions, 0) - 1);
    vec4 start = texelFetch(seenPositions, from, 0), seen = texelFetch(seenPositions, at, 0);
    // A see-through or hair-thin piece may have no surface of its own in the picture to measure from.
    if (start.w == 0.0) return 0.0;
    if (seen.w == 0.0) return 1e6;
    vec3 apart = seen.xyz - start.xyz;
    float along = dot(apart, -toEye);
    return along / max(length(apart + toEye * along), 0.000001);
}

// What the game reads from the surfaces round a point: whether it is held out of the dark edge, how much of the direct light it keeps, how much it is given back along an outline against the sun, and two pale rims,
// one on the side toward the sun and a fainter one on the far side when looked at against the light.
struct Outline { float held; float direct; float lift; float rim; float back; };

// Distances across the view are in the game's pixels, nine hundred to its height.
Outline outlines(ivec2 from, vec3 n, vec3 toEye, vec3 right, vec3 up, float nearness, float level, float reach)
{
    float pixel = float(textureSize(seenPositions, 0).y) / 900.0;
    vec2 outward = vec2(dot(n, right), dot(n, up));
    outward /= max(length(outward), 0.000001);
    vec2 sunward = vec2(dot(toSun, right), dot(toSun, up));
    sunward /= max(length(sunward), 0.000001);
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    float backlit = clamp(dot(-toEye, toSun), 0.0, 1.0);
    float close = clamp(stepsBack(from, toEye, outward * (clamp(reach, 0.0, 1.0) * 2.0 * pixel)) * 0.083776, 0.0, 1.0);
    float held = max(pow(facing, 0.2), 1.0 - close * close);
    float struck = clamp(dot(n, toSun), 0.0, 1.0) + 0.3 * held - 0.4;
    Outline o;
    o.held = clamp((held - 0.75) * 16.0, 0.0, 1.0);
    o.direct = clamp(o.held + clamp(struck * min(75.0 + 7.5 * nearness, 1.0 / max(fwidth(struck), 0.000001)), 0.0, 1.0), 0.0, 1.0);
    float wide = clamp(stepsBack(from, toEye, outward * vec2(6.0, 1.2) * (min(reach, 2.0) * pixel)) * 0.01, 0.0, 1.0);
    float against = clamp(dot(n, normalize(0.8 * toSun - toEye)) + 1.0, 0.0, 1.0);
    o.lift = clamp(4.0 * reach, 0.0, 1.0) * clamp((against * wide * backlit - 0.4) * 75.0, 0.0, 1.0);
    float lit = clamp(struck * 75.0, 0.0, 1.0) * clamp(5.0 * (1.0 - dot(toEye, toSun)), 0.0, 1.0);
    o.rim = clamp(((1.0 - facing) * close * lit - 0.4) * 75.0, 0.0, 1.0) * clamp(level * 6.0, 0.0, 1.0);
    float far = clamp(stepsBack(from, toEye, -sunward * (clamp(level, 0.0, 1.0) * 3.0 * pixel)) * 0.083776, 0.0, 1.0);
    o.back = clamp(clamp((far - 0.5) * 40.0, 0.0, 1.0) * (1.0 - facing) * backlit * 8.0, 0.0, 1.0) * clamp(level * 2.0, 0.0, 1.0);
    return o;
}

// The share of the sun the occlusion lets through: none up to half, all from about three quarters, in the game's few steps between. Each step is mixed over the one pixel it crosses.
float painted(float held)
{
    float level = clamp(held * 2.0 - 1.0, 0.0, 1.0) * (255.0 / 32.0);
    float nearest = floor(level + 0.5);
    return clamp((nearest - 1.0 + cut(level, nearest)) / 3.5, 0.0, 1.0);
}

// The shine mask under one look at its grain: soft hollows at two spacings that beat into strokes, in the sixty-four steps the game keeps the shine in.
float grained(float mask, float across)
{
    vec2 off = fract(vec2(across, across * 0.7)) - 0.5;
    vec2 dome = 1.0 - off * off;
    float share = mix(1.0, dome.x * dome.x * dome.y * dome.y, grainAmount);
    return min(floor(clamp(mask * share, 0.0, 1.0) * 255.0 / 4.0) * 4.0 / 252.0, 1.0);
}

// Off metal, the shine times a broad highlight and a glancing sheen is weakened with distance and cut into a faint step and a stronger one inside it, so strokes painted into the mask come out as lines.
float shineSteps(vec3 n, vec3 toEye, float shine, float level, float held)
{
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    float broad = max(dot(n, normalize(toSun + 0.3 * toEye)), 0.0);
    float wide = min(pow(broad, shineSpread) + held * pow(facing, 8.0), 1.0);
    float soft = shine * shine * clamp(level * 1.2, 0.0, 1.0) * pow(1.0 - facing, shineFall) * wide;
    return 0.05 * clamp((soft - 0.01) * 50.0, 0.0, 1.0) + 0.12 * clamp((soft - 0.05) * 20.0, 0.0, 1.0);
}

// Hair catches a highlight along its strands from the mesh tangent, squared by how directly the surface faces the viewer, in the game's thirty-two steps.
float strandHighlight(vec3 n, vec3 toEye)
{
    vec3 t = length(worldTangent) > 0.0 ? normalize(worldTangent) : vec3(1.0, 0.0, 0.0);
    vec3 x = normalize(-200.0 * toSun - toEye);
    float tx = dot(t, x);
    float tr = dot(t, reflect(-toEye, n));
    float kajiya = clamp(sqrt(max(1.0 - tx * tx, 0.0)) * sqrt(max(1.0 - tr * tr, 0.0)) - tx * tr, 0.0, 1.0);
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    return floor(pow(kajiya, 60.0) * facing * facing * 255.0 / 8.0) * 8.0 / 248.0;
}

// Hair takes two hard steps: a broad one that colours of any depth take, and one along the strands that fades out on pale colours.
float hairSteps(vec3 n, vec3 toEye, vec3 base, float shine, float strands, float level, float held)
{
    float facing = clamp(dot(n, toEye), 0.0, 1.0);
    float broad = max(dot(n, normalize(toSun + 0.3 * toEye)), 0.0);
    float near = clamp(level * 6.0, 0.0, 1.0);
    float s = near * shine * shine * min(pow(broad, 6.0) + held * pow(facing, 8.0), 1.0);
    float high = max(base.r, max(base.g, base.b));
    float low = min(base.r, min(base.g, base.b));
    float pale = high > 0.0 ? low / high : 0.0;
    float wash = 0.07 * clamp((s - 0.14) * 70.0, 0.0, 1.0) * clamp(1.0 - pale + 1.9 * high + 0.1, 0.0, 1.0);
    return wash + 0.15 * clamp((near * strands * s - 0.14) * 70.0, 0.0, 1.0) * (1.0 - clamp(3.0 * low, 0.0, 1.0));
}

// Metal takes up to three more suns of light in its own colour, in two steps, round a highlight that stands up and to the sun's side as the viewer sees it, and a little more where it mirrors what is above.
float metalShine(vec3 n, vec3 toEye, vec3 right, vec3 up, float shine)
{
    vec3 towards = normalize(right * (1.5 * dot(toSun, right)) + up * 0.6 + cross(right, up));
    float tight = pow(clamp(dot(n, towards), 0.0, 1.0), exp(3.0 + shine * shine));
    float above = reflect(-toEye, n).y * 0.5 + 0.2;
    float steps = clamp(0.2 * clamp((tight - 0.005) * 100.0, 0.0, 1.0) + 0.3 * clamp((tight - 0.14) * 70.0, 0.0, 1.0), 0.0, 1.0);
    return clamp(8.0 * shine * shine * min(clamp(8.0 * above * above, 0.0, 1.0) + 0.9, 1.0) * steps, 0.0, 1.0);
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
    // A face seen from behind is lit by its normal turned to the viewer.
    vec3 shape = normalize(worldNormal);
    vec3 n = dot(shape, toEye) < 0.0 ? -shape : shape;
    vec4 sampled = texture(albedoMap, on(albedoUv));
    float mask = dot(texture(specularMap, on(specularUv)), specularMask) + specularBase;
    float metal = smoothstep(0.35, 0.65, dot(texture(metalMap, on(metalUv)), metalMask) + metalBase);
    float opacity = dot(texture(opacityMap, on(opacityUv)), opacityMask) + opacityBase;
    // The game takes what an emission texture holds as linear light.
    vec3 glow = held(texture(glowMap, on(glowUv)), glowBlue) * (dot(texture(glowMaskMap, on(glowMaskUv)), glowMaskChannel) + glowMaskBase);
    vec3 base = surfaceColour(sampled);
    vec2 bumps = on(normalUv);
    if (hasNormal > 0.5) n = bumpedNormal(n, worldPosition, bumps, texture(normalMap, bumps).rg * (255.0 / 127.0) - 128.0 / 127.0);

    // The first two rows of the view's matrix point to the viewer's right and up, and the second is longer the narrower the view.
    vec3 right = normalize(vec3(viewProjection[0][0], viewProjection[1][0], viewProjection[2][0]));
    vec3 upRow = vec3(viewProjection[0][1], viewProjection[1][1], viewProjection[2][1]);
    float nearness = length(upRow) * gl_FragCoord.w;
    float level = shineReach * nearness;

    ivec2 seen = seenAt(worldPosition);
    // An eyeball's edges are looked for much closer by.
    Outline edge = outlines(seen, n, toEye, right, normalize(upRow), nearness, level, eyeball > 0.5 ? 0.25 * level : level);

    // Each look at the grain is cut into its own steps, and the steps are what is averaged.
    float across = dot(on(grainUv), grainAxis.xy) + grainAxis.z;
    vec2 slope = vec2(dFdx(across), dFdy(across));
    float strands = hair > 0.5 ? strandHighlight(n, toEye) : 0.0;
    float spread = 0.0, gleam = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float shine = grained(mask, across + dot(slope, pixelLooks[i]));
        spread += 0.25 * (hair > 0.5 ? hairSteps(n, toEye, base, shine, strands, level, edge.held) : shineSteps(n, toEye, shine, level, edge.held));
        gleam += 0.25 * metalShine(n, toEye, right, normalize(upRow), shine);
    }

    // The pale rims brighten as a highlight does, and the fainter one joins a metal's gleam.
    spread = clamp(clamp(spread + 0.4 * edge.rim, 0.0, 1.0) + 0.25 * edge.back, 0.0, 1.0);
    gleam = clamp(gleam + 0.25 * edge.back, 0.0, 1.0);

    // Only the shadows the model casts tell sun from shade.
    float sun = sunCut(seen);
    float open = painted(dot(texture(occlusionMap, on(occlusionUv)), occlusionMask) + occlusionBase);
    vec4 placed = viewProjection * vec4(worldPosition, 1.0);
    vec3 ambient = mix(topAmbient, bottomAmbient, 0.5 - 0.5 * placed.y / placed.w);
    // Looking toward the sun, what is closed in takes a little less ambient.
    float against = clamp(5.0 * dot(-toEye, toSun), 0.0, 1.0);
    vec3 shade = ambient * (1.0 - against * (1.0 - min(open + 0.8, 1.0)));
    vec3 direct = 0.8 * ambient + sun * (sunStrength - 0.8 * ambient);
    float lifted = open * mix(edge.direct, 1.0, edge.lift);
    vec3 dielectric = brightened(base, spread) * (shade + lifted * direct);
    vec3 metallic = base * (shade + (open * edge.direct + 3.0 * gleam) * direct);
    vec3 lit = mix(dielectric, metallic, metal);
    // An eyeball is lit less the farther off it is, and takes nearly twice the ambient.
    if (eyeball > 0.5) lit = base * (clamp(0.15 * nearness, 0.0, 1.0) * 0.6 + 0.4) * (1.8 * shade + lifted * direct);
    vec3 total = lit * exposure + glow * glowTint;

    // Dropped last: the cel steps above take screen derivatives too.
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;
    // The spots are laid over the exposed picture.
    color = vec4(toScreen(developed(total) + glints() * mix(glintShown.x, glintShown.y, sun)), 1.0);
}
