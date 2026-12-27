// Rocks, boulders and cliff blocks: Salt & Timber's stone (a nearly grey texture and its bumps, one layer a rock look) laid on
// from three sides, tinted by the biome's rock colour (the instance's colour) and the mesh's own shade and moss.
shader_type spatial;

uniform sampler2DArray st_rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray st_bump : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float st_tiles = 293.0;  // repeats in 1,024 m
uniform float big_look = 0.0;    // 1: rocks tens of metres tall: greyer, with lichen and streaks where water runs down
const float ST_ROCK_MEAN = 0.617;
#include "res://Game/Rewrite/Common.gdshaderinc"
global uniform vec2 rain_wetness;
varying flat float look;
varying vec3 world_pos;
varying vec3 world_n;

float rock_hash(vec2 p) { p = mod(p, 997.0); vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float rock_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p), u = f * f * (3.0 - 2.0 * f);
	return mix(mix(rock_hash(i), rock_hash(i + vec2(1.0, 0.0)), u.x), mix(rock_hash(i + vec2(0.0, 1.0)), rock_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	look = clamp(round(COLOR.a * 8.0) - 1.0, 0.0, 5.0); // instance colour alpha: rock look + 1, in eighths
}

void fragment() {
	vec3 w = pow(abs(world_n), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec3 at = world_pos;
	at.xz = mod(at.xz + world_origin, 1024.0); // (fixed to the world, not to the scene: its origin moves)
	float s = st_tiles / 1024.0;
	vec2 ux = at.zy * vec2(s, -s), uy = at.xz * s, uz = at.xy * vec2(s, -s);
	vec3 t = (texture(st_rock, vec3(ux, look)).rgb * w.x + texture(st_rock, vec3(uy, look)).rgb * w.y + texture(st_rock, vec3(uz, look)).rgb * w.z) / ST_ROCK_MEAN;
	vec2 bx = texture(st_bump, vec3(ux, look)).rg * 2.0 - 1.0, by = texture(st_bump, vec3(uy, look)).rg * 2.0 - 1.0, bz = texture(st_bump, vec3(uz, look)).rg * 2.0 - 1.0;
	vec3 bent = world_n + vec3(0.0, bx.y, bx.x) * w.x + vec3(by.x, 0.0, -by.y) * w.y + vec3(bz.x, bz.y, 0.0) * w.z;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(bent), 0.0)).xyz);
	vec3 base = COLOR.rgb; // sRGB, as the ground's palette
	if (big_look > 0.0) {
		base = mix(base, vec3(dot(base, vec3(0.333))), 0.85 * big_look) * (1.0 + 0.12 * big_look);
		vec2 side = abs(world_n.x) > abs(world_n.z) ? at.zy : at.xy;
		float patches = rock_noise(side * 0.28 + at.y * 0.05) * 0.6 + rock_noise(side * 0.9 + 7.0) * 0.4;
		vec3 lichen = rock_noise(side * 0.05 + 3.0) > 0.78 ? vec3(0.78, 0.55, 0.3) : vec3(0.68, 0.7, 0.6);
		base = mix(base, lichen, smoothstep(0.6, 0.7, patches) * (0.55 + 0.45 * max(world_n.y, 0.0)) * 0.65 * big_look);
		base *= 1.0 - 0.3 * smoothstep(0.55, 0.8, rock_noise(vec2(side.x * 0.45, at.y * 0.012))) * (1.0 - max(world_n.y, 0.0)) * big_look;
	}
	float wet = smoothstep(0.35, 0.65, rain_wetness.x + (t.r - 0.5) * 0.25) * mix(0.55, 1.0, max(world_n.y, 0.0));
	ALBEDO = pow(clamp(base * t, 0.0, 1.0), vec3(2.2)) * (1.0 - 0.45 * wet);
	ROUGHNESS = mix(0.9, 0.35, wet);
	SPECULAR = 0.35;
}

#define LIT_WORLD world_pos
#define LIT_UNDER (water_surface - world_pos.y)
#include "res://Game/Rewrite/Light.gdshaderinc"
