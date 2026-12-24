shader_type canvas_item;
// Placeholder for what lies past the pocket: a crumbling rim, then void. Covers the ground's square
// and a wide margin; the ground itself is cut out.

uniform vec2 rect_size = vec2(6144.0);   // px, set by PocketEdge
uniform float margin = 2048.0;           // px of void on each side
uniform float pixel = 4.0;
uniform float rim = 44.0;

uniform vec3 rock : source_color = vec3(0.23, 0.17, 0.24);
uniform vec3 rock_dark : source_color = vec3(0.12, 0.09, 0.15);
uniform vec3 deep : source_color = vec3(0.035, 0.03, 0.065);
uniform vec3 haze : source_color = vec3(0.12, 0.06, 0.2);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
	           mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	vec2 at = (floor(UV * rect_size / pixel) + 0.5) * pixel - margin;   // 0 at the ground's corner
	vec2 ground = rect_size - 2.0 * margin;
	vec2 past = max(max(-at, at - ground), vec2(0.0));
	float out_by = max(past.x, past.y);
	if (out_by <= 0.0) discard;

	// The rim breaks off unevenly, in chunks.
	float reach = rim * (0.55 + 0.9 * noise(at / 48.0)) + 10.0 * hash(floor(at / 16.0));
	if (out_by < pixel) COLOR = vec4(0.0, 0.0, 0.0, 1.0);
	else if (out_by < reach) {
		vec3 c = mix(rock, rock_dark, step(0.5, out_by / reach + 0.35 * (hash(at) - 0.5)));
		COLOR = vec4(out_by > reach - pixel ? vec3(0.0) : c, 1.0);
	} else {
		float cloud = noise(at / 260.0) * 0.65 + noise(at / 90.0) * 0.35;
		vec3 c = mix(deep, haze, floor(smoothstep(0.35, 0.8, cloud) * 4.0) / 4.0);
		float star = hash(floor(at / pixel) + 7.0);
		if (star > 0.9985) c = mix(vec3(0.55, 0.6, 0.95), vec3(1.0), step(0.9995, star));
		COLOR = vec4(c, 1.0);
	}
}
