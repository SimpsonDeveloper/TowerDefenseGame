// Shared by the things made of void: the player orb and the enemy portals.
// Everything snaps to art pixels and steps in time, so a shader sits next to hand-drawn sprites.

float void_hash(vec2 p) {
	p = fract(p * vec2(0.1031, 0.1030));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x);
}

// Smooth value noise, 0..1.
float void_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(void_hash(i), void_hash(i + vec2(1, 0)), f.x),
	           mix(void_hash(i + vec2(0, 1)), void_hash(i + vec2(1, 1)), f.x), f.y);
}

float void_fbm(vec2 p) {
	return void_noise(p) * 0.6 + void_noise(p * 2.1 + 7.3) * 0.28 + void_noise(p * 4.3 + 2.1) * 0.12;
}

vec2 void_rotate(vec2 p, float a) {
	return vec2(p.x * cos(a) - p.y * sin(a), p.x * sin(a) + p.y * cos(a));
}

// Position in whole art pixels from the centre of a quad `size` art pixels wide.
vec2 void_pixel(vec2 uv, float size) {
	return floor(uv * size) - size * 0.5 + 0.5;
}

float void_step_time(float t, float fps) {
	return floor(t * fps) / fps;
}
