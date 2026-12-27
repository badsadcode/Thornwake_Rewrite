// Wind on plants, shared by grass, flora, shrubs and trees.
// - Gusts are patches of stronger wind (tens of metres) carried downwind: the waves that sweep across a meadow. Wind.cs adds
//   up how far they have come (gust_travel), so neither a change of speed nor of direction ever moves them back.
// - Plants lean with the wind's drag (speed squared), saturating (they never fold flat), more inside a gust.
// - Around the lean each plant swings at its own natural, slow rate (stiffness: grass ~0.7 Hz, trees ~0.25 Hz), with only a
//   faint flutter on top. Never multiply TIME by the wind: after an hour every gust would throw the swing about.
// Needs the global uniform wind (dir.x, strength: 1 = 8 m/s, dir.z, gust).
#include "res://Game/Rewrite/Common.gdshaderinc"
global uniform vec4 wind_field;  // y = steady strength (speed / 8), z = gustiness 0..1
global uniform vec2 gust_travel; // metres, wrapped at 1,024
// The regional wind around (WindMap.cs): r, g direction, b speed / 32. wind_map_frame: the map's corner in scene coordinates
// (x, y), 1 / size (z), and w = the player's wind over the map's wind at the player (storm gusts and outflow carried to
// every plant), 0 = one wind everywhere.
global uniform sampler2D wind_map : filter_linear, repeat_disable;
global uniform vec4 wind_map_frame;

float ws_hash(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float ws_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
	return mix(mix(ws_hash(i), ws_hash(i + vec2(1.0, 0.0)), u.x), mix(ws_hash(i + vec2(0.0, 1.0)), ws_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
// The same, repeating after n cells.
float ws_tiled(vec2 p, float n) {
	vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f), a = mod(i, n), b = mod(i + 1.0, n);
	return mix(mix(ws_hash(a), ws_hash(vec2(b.x, a.y)), u.x), mix(ws_hash(vec2(a.x, b.y)), ws_hash(b), u.x), u.y);
}

// A place that stays the same when the scene's origin moves: for a plant's own random look and swing.
vec2 rooted(vec2 xz) { return mod(xz + world_origin, 1024.0); }

// Direction (xy) and strength (z, speed / 8) of the wind at a scene position.
vec3 wind_here(vec2 xz) {
	vec3 g = vec3(normalize(wind.xz + vec2(1e-4)), wind_field.y);
	if (wind_map_frame.w <= 0.0) return g;
	vec2 uv = (xz - wind_map_frame.xy) * wind_map_frame.z;
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return g;
	vec3 m = textureLod(wind_map, uv, 0.0).rgb;
	return vec3(normalize(m.xy * 2.0 - 1.0 + vec2(1e-4)), min(3.0, m.z * 4.0 * wind_map_frame.w));
}

// 0..1: how much of a gust is passing over this point now.
float wind_gust(vec2 xz) {
	vec2 q = xz + world_origin - gust_travel;
	float g = ws_tiled(q / 32.0, 32.0) * 0.6 + ws_tiled(q * (96.0 / 1024.0) + 13.7, 96.0) * 0.4;
	return smoothstep(0.3, 0.8, g) * (0.4 + 0.6 * wind_field.z) + (1.0 - wind_field.z) * 0.3;
}

// World-space offset (x, z) of a plant's tip of the given height (m), and how far it dips (y, negative).
vec3 wind_bend(vec2 xz, float phase, float height, float stiffness) {
	vec3 here = wind_here(xz);
	float s = here.z, gust = wind_gust(xz), push = s * s * (0.3 + 1.0 * gust);
	float lean = height * (1.0 - exp(-push * 0.8)) * 0.6;
	// Natural swing: slow, bigger in stronger wind and as gusts come and go.
	float swing = sin(TIME * TAU * stiffness + phase) * height * (0.03 + 0.09 * s) * (0.5 + 0.5 * gust);
	float flutter = sin(TIME * TAU * stiffness * 2.7 + phase * 3.1) * height * 0.012 * s;
	vec2 d = here.xy, off = d * (lean + swing) + vec2(-d.y, d.x) * (flutter + swing * 0.25);
	// The tip moves on an arc: it dips as it bends.
	return vec3(off.x, -min(height * 0.5, dot(off, off) / max(2.0 * height, 0.01)), off.y);
}
