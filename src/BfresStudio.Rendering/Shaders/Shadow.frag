// The sun's depth picture holds nothing but depth; this only drops what a material cuts out.

in vec2 texCoord;
in vec2 secondCoord;

uniform sampler2D opacityMap;
uniform float opacityUv;
uniform mat3x2 opacityTransform;
uniform vec4 opacityMask;
uniform float opacityBase;
uniform int alphaFunction;
uniform float alphaReference;

void main()
{
    float opacity = opened(dot(texture(opacityMap, laidOn(mix(texCoord, secondCoord, opacityUv), opacityTransform)), opacityMask) + opacityBase);
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;
}
