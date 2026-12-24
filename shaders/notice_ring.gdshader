shader_type canvas_item;

// The distance at which enemies notice turrets, as one outline round all of them. NoticeRings.cs
// passes in where the turrets are; everything about how it looks is here. A hard edge says where the
// line is, and a haze on the inner side, drawn slowly inward, says which side is the dangerous one.

const int MAX_TURRETS = 64;

uniform vec2 turrets[MAX_TURRETS];
uniform int turret_count = 0;
// Half a turret's side: the range is measured from its edge.
uniform float half_side = 64.0;
uniform float range = 300.0;

uniform vec4 ink : source_color = vec4(1.0, 0.35, 0.29, 1.0);
uniform vec4 shade : source_color = vec4(0.10, 0.02, 0.08, 1.0);
// World pixels per drawn pixel.
uniform float pixel = 4.0;
// World pixels per second.
uniform float speed = 48.0;
// How far in from the edge it reaches.
uniform float depth = 96.0;
uniform float haze : hint_range(0.0, 1.0) = 0.6;

varying vec2 world;

void vertex() {
	world = VERTEX;
}

// Ordered dither: the share of pixels to keep, turned into a pattern.
float bayer(vec2 cell) {
	ivec2 c = ivec2(mod(cell, 4.0));
	int m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
	return (float(m[c.y * 4 + c.x]) + 0.5) / 16.0;
}

// How far inside the edge a point is. Negative outside.
float inside_by(vec2 p) {
	float nearest = 1e6;
	for (int i = 0; i < turret_count; i++)
		nearest = min(nearest, length(max(abs(p - turrets[i]) - half_side, 0.0)));
	return range - nearest;
}

void fragment() {
	vec2 cell = floor(world / pixel);
	float in_by = inside_by((cell + 0.5) * pixel);
	vec4 c = vec4(0.0);

	if (in_by > 0.0 && in_by < depth) {
		float fade = 1.0 - in_by / depth;
		float pull = 0.5 + 0.5 * cos((in_by - TIME * speed) / depth * TAU);

		if (in_by < pixel) c = shade;
		else if (in_by < pixel * 2.0) c = ink;
		else if (fade * fade * (0.45 + 0.5 * pull) > bayer(cell)) c = vec4(ink.rgb, ink.a * haze);
	}
	COLOR = c;
}
