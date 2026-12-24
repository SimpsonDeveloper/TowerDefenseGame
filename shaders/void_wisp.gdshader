shader_type canvas_item;

// A scrap torn off the player orb. Holes open in it until nothing is left. The particle's alpha is
// the life it has left, its red which scrap it is.

#include "res://shaders/void_noise.gdshaderinc"

uniform float pixels = 14.0;
uniform vec3 void_black : source_color = vec3(0.02, 0.016, 0.035);
uniform vec3 void_dark : source_color = vec3(0.102, 0.094, 0.149);
uniform vec3 void_mid : source_color = vec3(0.204, 0.208, 0.29);
uniform vec3 void_light : source_color = vec3(0.373, 0.361, 0.51);

varying flat vec2 fate;   // life left, which scrap

void vertex() {
	fate = COLOR.ar;
}

void fragment() {
	vec2 p = void_pixel(UV, pixels);
	float life = fate.x;
	float edge = 1.0 - length(p) / (pixels * 0.5);

	// Torn along one direction, a different one for each scrap, so it reads as a shred and not a puff.
	vec2 grain = void_rotate(p, fate.y * 6.28) * vec2(0.2, 0.5);
	float shred = void_noise(grain + fate.y * 91.0) * 0.8 + edge * 0.4;
	float gone = mix(1.0, 0.52, life);
	if (edge < 0.0 || shred < gone) discard;

	vec3 col = life > 0.65 ? void_black : life > 0.35 ? void_dark : void_mid;
	if (shred > gone + 0.14) col = void_light;
	COLOR = vec4(col, 0.25 + 0.75 * smoothstep(0.0, 0.6, life));
}
