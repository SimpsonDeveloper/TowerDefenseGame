shader_type canvas_item;

// Where a wave comes through: a hole torn in the ground, not a drawn circle. Shares its look with
// the player orb. `intensity` opens it (0 shut, 1 idle, above 1 flaring) and is set from script.

#include "res://shaders/void_noise.gdshaderinc"

uniform float pixels = 96.0;
uniform float radius = 30.0;
uniform float tear = 15.0;                                 // how ragged the edge is
uniform float intensity : hint_range(0.0, 2.0) = 1.0;
uniform float time_offset = 0.0;                           // so portals do not move in step

uniform vec3 abyss : source_color = vec3(0.02, 0.012, 0.035);
uniform vec3 deep : source_color = vec3(0.129, 0.047, 0.2);
uniform vec3 murk : source_color = vec3(0.263, 0.102, 0.49);
uniform vec3 rim_dark : source_color = vec3(0.545, 0.059, 0.024);
uniform vec3 rim : source_color = vec3(0.93, 0.07, 0.0);
uniform vec3 rim_hot : source_color = vec3(1.0, 0.79, 0.77);

void fragment() {
	float t = void_step_time(TIME + time_offset, 12.0);
	vec2 p = void_pixel(UV, pixels);
	float r = length(p);
	vec2 dir = p / max(r, 0.001);

	// The edge: wide bites that drift slowly, and claws that snap in and out over them.
	float bite = void_noise(dir * 1.7 + vec2(t * 0.25, time_offset)) - 0.5;
	float claw = pow(void_noise(void_rotate(dir, r * 0.03) * 5.0 - t * 0.6), 3.0);
	float open = min(intensity, 1.0);
	float edge = (radius + bite * tear + claw * tear * (0.8 + intensity * 0.5)) * open
		+ max(intensity - 1.0, 0.0) * 6.0;
	float depth = edge - r;

	if (depth < 0.0) {
		// Sparks torn off the edge.
		float spark = void_hash(p + floor(t * 6.0));
		if (depth < -9.0 * open || spark < 0.985) discard;
		COLOR = vec4(rim, 1.0);
	} else {
		// Things turning in the dark, faster the deeper they are.
		vec2 q = void_rotate(p, 40.0 / (r + 6.0) - t * 1.3) * 0.085;
		float murkiness = void_fbm(q + void_fbm(q * 1.5 + t * 0.3) * 2.0);
		vec3 col = abyss;
		if (murkiness > 0.50 && r > 6.0) col = deep;
		if (murkiness > 0.62 && r > 9.0) col = murk;

		float glow = 3.0 + intensity * 1.6;
		if (depth < glow + 2.0) col = rim_dark;
		if (depth < glow) col = rim;
		if (depth < glow - 2.6 && void_noise(dir * 6.0 + t) > 0.45) col = rim_hot;
		if (depth < 1.1) col = abyss;
		COLOR = vec4(col, 1.0);
	}
}
