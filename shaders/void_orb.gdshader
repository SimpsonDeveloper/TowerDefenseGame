shader_type canvas_item;

// The player: a knot of void that cannot hold its own shape. Draw on a quad of `pixels` art pixels.

#include "res://shaders/void_noise.gdshaderinc"

uniform float pixels = 64.0;
uniform float body_radius = 13.0;
uniform float lash_length = 13.0;                          // how far tendrils reach past the body
uniform vec2 drag = vec2(0.0);                             // where tendrils stream to; length 0..1.6
uniform float trail = 15.0;                                // how far drag 1 carries their tips
uniform float rage : hint_range(0.0, 1.0) = 0.0;           // 1 while dashing

uniform vec3 void_black : source_color = vec3(0.02, 0.016, 0.035);
uniform vec3 void_dark : source_color = vec3(0.102, 0.094, 0.149);
uniform vec3 void_mid : source_color = vec3(0.204, 0.208, 0.29);
uniform vec3 void_light : source_color = vec3(0.373, 0.361, 0.51);
uniform vec3 red_dark : source_color = vec3(0.545, 0.059, 0.024);
uniform vec3 red_hot : source_color = vec3(1.0, 0.18, 0.12);
uniform vec3 blue_dark : source_color = vec3(0.0, 0.2, 0.75);
uniform vec3 blue_hot : source_color = vec3(0.435, 0.827, 1.0);

void fragment() {
	float t = void_step_time(TIME, 14.0);
	vec2 p = void_pixel(UV, pixels);
	float r = length(p);

	// Movement bends the tendrils and nothing else: the further out from the body, the further the
	// space they are drawn in is carried along the drag. The body itself never changes shape.
	float out_far = smoothstep(body_radius - 2.0, body_radius + lash_length, r);
	vec2 swept = p - drag * trail * out_far * out_far;
	float swept_r = length(swept);
	vec2 dir = swept / max(swept_r, 0.001);

	// Tendrils: spikes of noise around the rim, sampled on a circle so there is no seam. They curl
	// with distance.
	vec2 curled = void_rotate(dir, swept_r * 0.055 - t * 1.1);
	float spike = void_noise(curled * 3.2 + vec2(t * 0.9, -t * 0.7));
	spike = pow(smoothstep(0.42, 0.95, spike), 1.4);
	float reach = body_radius + (void_noise(dir * 2.0 + t * 1.7) - 0.5) * 4.0
		+ spike * lash_length * (0.65 + 0.35 * min(length(drag), 1.0) + rage * 0.5);

	if (r > body_radius - 2.0 && swept_r > reach) discard;

	// The storm inside: noise fed through noise, wound tighter towards the middle.
	vec2 q = void_rotate(p, 26.0 / (r + 5.0) + t * 1.6) * 0.13;
	float warp = void_fbm(q + vec2(t * 0.35, -t * 0.5));
	float storm = void_fbm(q * 1.4 + warp * 2.6 - t * 0.25);

	vec3 col = void_dark;
	if (storm < 0.40) col = void_black;
	if (storm > 0.55) col = void_mid;
	if (storm > 0.66) col = void_light;

	// Hot seams, red on one side of a slow split and blue on the other.
	float seam = abs(warp - 0.5);
	bool red = void_noise(q * 0.8 + vec2(9.0, t * 0.6)) > 0.48;
	float heat = 0.045 + rage * 0.05;
	if (r < body_radius + 2.0) {
		if (seam < heat) col = red ? red_dark : blue_dark;
		if (seam < heat * 0.42) col = red ? red_hot : blue_hot;
	}

	// A black rim, like every sprite in the game.
	if (swept_r > reach - 1.3 && r > body_radius - 2.0) col = void_black;

	// The eye: it never sits still.
	vec2 jitter = floor((vec2(void_noise(vec2(t * 3.0, 1.0)), void_noise(vec2(4.0, t * 3.0))) - 0.5) * 5.0);
	float eye = length((p - jitter) * vec2(1.0, 1.0 + void_noise(vec2(t * 2.0)) * 1.4));
	if (eye < 5.2) col = void_black;
	if (eye < 3.2 + rage) col = red ? red_hot : blue_hot;
	if (eye < 1.7 + rage) col = vec3(1.0);

	COLOR = vec4(col, 1.0);
}
