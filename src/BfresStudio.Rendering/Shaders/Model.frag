// The view's own shading: clay and textured under a headlight, one colour for wireframe, and white for the outline's mask.

in vec3 worldNormal;
in vec3 worldPosition;
in vec2 texCoord;
in vec2 secondCoord;
uniform vec3 eye;
uniform float albedoUv;
uniform mat3x2 albedoTransform;
uniform vec3 tint;
uniform float tintAmount;
uniform int mode;
uniform float hasTexture;
uniform int alphaFunction;
uniform float alphaReference;
uniform sampler2D albedo;
out vec4 color;
void main()
{
    if (mode == 3)
    {
        color = vec4(1.0);
        return;
    }

    if (mode == 2)
    {
        color = vec4(mix(vec3(0.80), tint, tintAmount), 1.0);
        return;
    }

    vec3 n = normalize(worldNormal);
    vec3 toEye = normalize(eye - worldPosition);
    if (dot(n, toEye) < 0.0) n = -n;
    float headlight = max(dot(n, toEye), 0.0);
    float sky = n.y * 0.5 + 0.5;
    vec3 ambient = mix(vec3(0.16, 0.15, 0.15), vec3(0.34, 0.35, 0.37), sky);
    vec3 baseColor = clayColor;
    if (mode == 1 && hasTexture > 0.5)
    {
        vec4 sampled = texture(albedo, laidOn(mix(texCoord, secondCoord, albedoUv), albedoTransform));
        baseColor = sampled.rgb;
        if (!alphaPass(opened(sampled.a), alphaFunction, alphaReference)) discard;
    }
    vec3 lit = baseColor * (ambient + headlight * 0.62);
    color = vec4(mix(lit, tint * (0.35 + headlight * 0.75), tintAmount), 1.0);
}
