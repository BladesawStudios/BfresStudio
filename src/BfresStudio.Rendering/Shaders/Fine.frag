// Lays a picture twice as fine as the view down on it: each pixel takes the mean of its four, as light, and each of its four samples the depth of one of them.

uniform sampler2D fineColour;
uniform sampler2D fineDepth;

out vec4 color;

void main()
{
    ivec2 first = ivec2(gl_FragCoord.xy) * 2;
    // Colours arrive already weighted by how much of their fine pixel they cover; what only adds light covers none of it.
    vec3 light = vec3(0.0);
    float covered = 0.0;
    for (int i = 0; i < 4; i++)
    {
        vec4 fine = texelFetch(fineColour, first + ivec2(i & 1, i >> 1), 0);
        float share = max(fine.a, max(fine.r, max(fine.g, fine.b)));
        if (share > 0.0) light += 0.25 * share * asLight(fine.rgb / share);
        covered += 0.25 * fine.a;
    }

    float share = max(covered, max(light.r, max(light.g, light.b)));
    color = vec4(share > 0.0 ? share * toScreen(light / share) : vec3(0.0), covered);
    gl_FragDepth = texelFetch(fineDepth, first + ivec2(gl_SampleID & 1, (gl_SampleID >> 1) & 1), 0).r;
}
