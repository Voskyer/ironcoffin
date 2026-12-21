// Full-screen CRT pass drawn over everything: scanlines, a slow rolling refresh band, mains flicker and a tube vignette.
// It only darkens / tints what is under it, so it costs almost nothing and never blurs the pixel art.
shader_type canvas_item;

uniform float scanlines : hint_range(0.0, 1.0) = 0.35;
uniform float flicker : hint_range(0.0, 1.0) = 0.25;
uniform vec3 phosphor : source_color = vec3(0.35, 1.0, 0.5);

void fragment() {
	vec2 uv = SCREEN_UV;
	// every third screen row is dimmed
	float row = step(mod(FRAGCOORD.y, 3.0), 1.0);
	float dark = row * scanlines * 0.42;
	// tube edges fall off
	float edge = distance(uv, vec2(0.5)) * 1.25;
	dark += smoothstep(0.55, 1.05, edge) * 0.55;
	// mains flicker: fast shimmer plus the odd dropped frame
	float shimmer = 0.5 + 0.5 * sin(TIME * 52.0);
	float drop = step(0.965, fract(sin(floor(TIME * 11.0) * 91.7) * 43758.5453));
	dark += flicker * (0.035 * shimmer + 0.06 * drop);
	// refresh band crawling down the glass
	float band = 1.0 - smoothstep(0.0, 0.07, abs(fract(uv.y - TIME * 0.06) - 0.5));
	float glow = band * (0.02 + 0.05 * flicker);
	float a = clamp(dark + glow, 0.0, 1.0);
	COLOR = vec4(phosphor * (glow / max(a, 0.0001)), a);
}
