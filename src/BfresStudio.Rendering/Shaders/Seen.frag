// The surfaces the camera sees: where each pixel's is, and which way it faces, with what a material cuts out dropped.

in vec3 worldNormal;
in vec3 worldPosition;
in vec2 texCoord;
in vec2 secondCoord;

uniform vec3 eye;
uniform sampler2D opacityMap;
uniform float opacityUv;
uniform mat3x2 opacityTransform;
uniform vec4 opacityMask;
uniform float opacityBase;
uniform int alphaFunction;
uniform float alphaReference;

layout(location = 0) out vec4 position;
layout(location = 1) out vec4 facing;

void main()
{
    float opacity = opened(dot(texture(opacityMap, laidOn(mix(texCoord, secondCoord, opacityUv), opacityTransform)), opacityMask) + opacityBase);
    if (!alphaPass(opacity, alphaFunction, alphaReference)) discard;
    vec3 n = normalize(worldNormal);
    position = vec4(worldPosition, 1.0);
    facing = vec4(dot(n, eye - worldPosition) < 0.0 ? -n : n, 0.0);
}
