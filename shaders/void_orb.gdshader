shader_type canvas_item;

// The player: a knot of void that cannot hold its own shape. Draw on a quad of `pixels` art pixels.

#include "res://shaders/void_noise.gdshaderinc"

uniform float pixels = 64.0;
uniform float body_radius = 13.0;
uniform float lash_length = 13.0;                          // how far tendrils reach past the body
uniform vec2 drag = vec2(0.0);                             // away from where it is going; 1 walking, more in a dash
uniform float squash = 0.3;                               // how flat drag 1 presses the front
uniform float stretch = 0.85;                               // how much longer it draws the back
uniform float sweep = 0.032;                                // how far it bends the top and bottom back
uniform float taper = 0.022;                               // how fast the back narrows
uniform float rage : hint_range(0.0, 1.0) = 0.0;           // 1 while dashing

uniform vec3 void_black : source_color = vec3(0.02, 0.016, 0.035);
uniform vec3 void_dark : source_color = vec3(0.102, 0.094, 0.149);
uniform vec3 void_mid : source_color = vec3(0.204, 0.208, 0.29);
uniform vec3 void_light : source_color = vec3(0.373, 0.361, 0.51);
uniform vec3 red_dark : source_color = vec3(0.545, 0.059, 0.024);
uniform vec3 red_hot : source_color = vec3(1.0, 0.18, 0.12);
uniform vec3 blue_dark : source_color = vec3(0.0, 0.2, 0.75);
uniform vec3 blue_hot : source_color = vec3(0.435, 0.827, 1.0);

// Movement bends the whole orb, storm and all. Returns where a point of the bent orb sits on the orb
// at rest: pressed flat in front, drawn out behind, its flanks swept back.
vec2 unbend(vec2 p) {
	float pull = length(drag);
	if (pull < 0.01) return p;
	vec2 back = drag / pull;
	vec2 side = vec2(-back.y, back.x);
	float along = dot(p, back);
	float across = dot(p, side);

	along -= sweep * pull * across * across;
	across *= 1.0 + taper * pull * max(along, 0.0);
	along *= along > 0.0 ? 1.0 / (1.0 + stretch * pull) : 1.0 / (1.0 - squash * min(pull, 1.6));
	return back * along + side * across;
}

void fragment() {
	float t = void_step_time(TIME, 14.0);
	vec2 seen = void_pixel(UV, pixels);
	vec2 p = unbend(seen);
	float r = length(p);
	vec2 dir = p / max(r, 0.001);

	// Tendrils: spikes of noise around the rim, sampled on a circle so there is no seam. They curl
	// with distance, and lie down as it speeds up, so the bent body is what shows.
	vec2 curled = void_rotate(dir, r * 0.055 - t * 1.1);
	float spike = void_noise(curled * 3.2 + vec2(t * 0.9, -t * 0.7));
	spike = pow(smoothstep(0.42, 0.95, spike), 1.4);
	float tucked = 1.0 - 0.5 * min(length(drag), 1.0);
	float reach = body_radius + (void_noise(dir * 2.0 + t * 1.7) - 0.5) * 4.0
		+ spike * lash_length * 0.65 * tucked;

	if (r > reach) discard;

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
	if (r > reach - 1.3) col = void_black;

	// The eye: it never sits still, and leads the way.
	vec2 jitter = floor((vec2(void_noise(vec2(t * 3.0, 1.0)), void_noise(vec2(4.0, t * 3.0))) - 0.5) * 5.0);
	float eye = length((seen + drag * 2.0 - jitter) * vec2(1.0, 1.0 + void_noise(vec2(t * 2.0)) * 1.4));
	if (eye < 5.2) col = void_black;
	if (eye < 3.2 + rage) col = red ? red_hot : blue_hot;
	if (eye < 1.7 + rage) col = vec3(1.0);

	COLOR = vec4(col, 1.0);
}
