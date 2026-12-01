// What a fragment shader drawn on the model's own vertices shares for a face cut open for its eyes; it follows Common.glsl.

in vec2 thirdCoord;
in vec2 fourthCoord;
uniform float hasOpenings;
uniform sampler2D lashMap;
uniform sampler2D browMap;
uniform mat3x2 lashTransform;
uniform mat3x2 browTransform;

// What the material tests for transparency: the opacity given, or on such a face the sum that cuts it. Both textures stop at their edges, as the games sample them.
float opened(float opacity)
{
    if (hasOpenings < 0.5) return opacity;
    float lash = texture(lashMap, clamp(laidOn(thirdCoord, lashTransform), 0.0, 1.0)).a;
    vec4 brow = texture(browMap, clamp(laidOn(fourthCoord, browTransform), 0.0, 1.0));
    return clamp(lash + brow.a + 1.0 - brow.g, 0.0, 1.0);
}
