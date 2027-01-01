#version 150

uniform vec4 spritePos;
uniform vec3 glowColor;
in vec2 pixpos;
out vec4 fragColor;

void main()
{
    // spritePos.zw is the full quad size. The visible circle has unit radius.
    vec2 p = 2.0 * (pixpos - spritePos.xy) / spritePos.zw;
    float r2 = dot(p, p);
    float edge = max(1.0 - r2, 0.0);
    float halo = 0.32 * exp(-5.0 * r2) * edge * edge;
    float core = 1.0 - smoothstep(0.003, 0.026, r2);

    // Tint the center toward white without losing the intensity animation.
    float peak = max(glowColor.r, max(glowColor.g, glowColor.b));
    vec3 hotColor = mix(glowColor, vec3(peak), 0.65);
    fragColor = vec4(hotColor * core + glowColor * halo, 0.0);
}
