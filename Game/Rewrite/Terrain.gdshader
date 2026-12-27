// The ground: Salt & Timber's four layers (GroundSaltTimber.gdshaderinc: grass, forest floor, rock, gravel) in the colours of
// Thornwake's biomes. Palette in sRGB, made linear at the end.
// Vertex data: UV2.x = grass cover from the plant fields, UV2.y = terrain edit amount (0 untouched … 1 = 0.5 m or more dug or
// raised), or below 0: scree (−1 = all loose rock), COLOR = (forest cover, mountain share, beach, submerged bed: 0.5 + depth
// below water / 2 m), CUSTOM0–3 = the biome.
shader_type spatial;

uniform bool show_grid = false;
uniform float biome_debug = 0.0; // 1: the biome map's colours (F4)
uniform float sea_level = 0.0;
global uniform vec2 rain_wetness;
global uniform vec4 wind;
global uniform vec2 terrain_fold; // the scene origin's world xz folded to 65,536 m: no pattern swims or repeats in strips
// Molten lava (LavaMap.cs): r = molten, g = crusted, around the nearest active volcano.
global uniform sampler2D lava_map : filter_linear, repeat_disable;
global uniform vec4 lava_frame; // xy: the map's centre in scene coordinates, z: size (m), w: 1 when there is lava to draw
#include "res://Game/Rewrite/WindSway.gdshaderinc"
#include "res://Game/Rewrite/GroundSaltTimber.gdshaderinc"

varying vec3 world_normal;
varying vec3 world;           // scene position
varying float under_water;    // metres, down to 1 (what the mesh knows)
varying vec4 biome_a;         // grass colour, snow cover
varying vec4 biome_b;         // dry-ground colour, plant cover
varying vec4 biome_c;         // packed map colour, rock looks, weight of the second, rock exposure
varying vec4 biome_d;         // rock colour, wetness
varying flat float map_packed;

// (lattice cells wrapped to 0–1000: beyond that, float rounding breaks the noise along straight lines)
float hash(vec2 p) { p = mod(p, 1000.0); vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void vertex() {
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	under_water = (COLOR.a - 0.5) * 2.0;
	biome_a = CUSTOM0; biome_b = CUSTOM1; biome_c = CUSTOM2; biome_d = CUSTOM3;
	map_packed = CUSTOM2.r;
}

void fragment() {
	vec2 p = mod(world.xz + terrain_fold, 65536.0);
	vec2 near_p = mod(world.xz + world_origin, 1024.0); // for the textures: finer than a float is at 65 km
	float h = world.y - sea_level, dist = length(VERTEX), far = smoothstep(15.0, 160.0, dist);
	float cover = UV2.x, forest = COLOR.r, mountain = COLOR.g, beach = COLOR.b, submerged = smoothstep(0.5, 0.8, COLOR.a);
	float slope = 1.0 - clamp(world_normal.y, 0.0, 1.0);
	// A sheer face is rock however its corners' normals lean: a tall wall is long thin triangles from lip to foot, and the
	// lip's upward normals drew strips of grass all down it.
	vec3 face = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	float face_up = abs((INV_VIEW_MATRIX * vec4(face, 0.0)).y);
	slope = max(slope, (1.0 - face_up) * (1.0 - smoothstep(0.35, 0.55, face_up)));
	float n1 = vnoise(p * 0.012), n2 = vnoise(p * 0.21), n3 = vnoise(p * 1.7);

	// Grass and dry ground in the biome's colours.
	vec3 grass = mix(biome_a.rgb, biome_b.rgb, n1);
	grass = mix(grass, biome_b.rgb * vec3(1.08, 1.04, 0.95), smoothstep(0.6, 0.95, n2) * 0.35);
	grass = mix(biome_b.rgb * vec3(1.05, 1.0, 0.92), grass, smoothstep(0.0, 1.0, biome_b.a * 1.3 + (n2 - 0.5) * 0.5));
	// Dense grass shades and enriches the ground under it, so the plants' patches read to the horizon.
	grass = mix(grass, mix(grass * vec3(1.03, 1.01, 0.94), biome_a.rgb * vec3(0.84, 0.9, 0.8), smoothstep(0.2, 0.9, cover)), 0.4 * biome_b.a);
	StLayer st_g = st_ground(ST_GRASS, near_p, far), st_l = st_ground(ST_LITTER, near_p, far), st_s = st_ground(ST_GRAVEL, near_p, far);
	// Green country takes the meadow's own colours, light and dark as the biome has them; the rest keeps its own.
	float lush = clamp(biome_b.a, 0.0, 1.0) * smoothstep(-0.02, 0.07, grass.g - grass.r);
	float light = clamp(dot(grass, vec3(0.3, 0.59, 0.11)) / 0.38, 0.6, 1.4);
	vec3 meadow = ST_MEAN[ST_GRASS] * mix(vec3(0.86, 0.99, 0.85), vec3(1.13, 1.05, 0.86), smoothstep(0.3, 0.7, n1 * 0.65 + n2 * 0.35)) * mix(1.0, light, 0.5);
	vec3 dry_ground = grass * mix(vec3(1.0), st_s.detail, 0.8);
	grass = mix(grass, meadow, 0.8 * lush) * st_g.detail;
	float barren = st_over(1.0 - smoothstep(0.12, 0.6, biome_b.a + (n2 - 0.5) * 0.3), st_s.height, st_g.height);
	grass = mix(grass, dry_ground, barren);
	vec4 surface = mix(st_g.surface, st_s.surface, barren); // slope xy, roughness, cavity of the ground that shows

	// Forest floor, alpine meadow.
	vec3 woods = biome_a.rgb * vec3(0.70, 0.71, 0.69);
	woods = mix(woods, ST_MEAN[ST_LITTER], 0.65 * clamp(biome_b.a, 0.0, 1.0)) * st_l.detail;
	float to_woods = st_over(smoothstep(0.2, 0.85, forest + (n3 - 0.5) * 0.35), st_l.height, st_g.height);
	surface = mix(surface, st_l.surface, to_woods);
	vec3 c = mix(grass, woods, to_woods);
	c = mix(c, vec3(0.470, 0.460, 0.350), smoothstep(1300.0, 2300.0, h) * 0.65 * min(1.0, biome_b.a));

	// Bare rock on steep slopes everywhere, and in patches on gentler ground in rocky biomes. Six reads, only where some can show.
	vec3 rock = biome_d.rgb, rock_bump = vec3(0.0);
	float rock_relief = 0.0, rock_rough = 0.9, rock_cavity = 1.0;
	if (slope > 0.12 || biome_c.a > 0.01 || UV2.y < 0.0) {
		vec3 w = pow(abs(world_normal), vec3(4.0));
		w /= w.x + w.y + w.z;
		vec3 at = vec3(near_p.x, h, near_p.y);
		float wide = 0.4 + 0.4 * far;
		StLayer rx = st_mix(st_sample(ST_ROCK, at.zy * (137.0 / 1024.0)), st_sample(ST_ROCK, at.zy * (25.0 / 1024.0)), wide);
		StLayer ry = st_mix(st_sample(ST_ROCK, at.xz * (137.0 / 1024.0)), st_sample(ST_ROCK, at.xz * (25.0 / 1024.0)), wide);
		StLayer rz = st_mix(st_sample(ST_ROCK, at.xy * (137.0 / 1024.0)), st_sample(ST_ROCK, at.xy * (25.0 / 1024.0)), wide);
		rock = mix(biome_d.rgb, ST_MEAN[ST_ROCK], 0.35) * (rx.detail * w.x + ry.detail * w.y + rz.detail * w.z) * (0.9 + 0.25 * n1);
		rock_relief = (rx.height * w.x + ry.height * w.y + rz.height * w.z - 0.6) * 1.5;
		rock_rough = rx.surface.z * w.x + ry.surface.z * w.y + rz.surface.z * w.z;
		rock_cavity = rx.surface.w * w.x + ry.surface.w * w.y + rz.surface.w * w.z;
		rock_bump = vec3(0.0, rx.surface.y, rx.surface.x) * w.x + vec3(ry.surface.x, 0.0, ry.surface.y) * w.y + vec3(rz.surface.xy, 0.0) * w.z;
	}
	float exposure = biome_c.a * (0.25 + 0.75 * smoothstep(0.35, 0.75, n2 + (n1 - 0.5) * 0.4));
	// (its edge follows the stones and a few-metre noise, not the triangles)
	float rocky = smoothstep(0.30, 0.52, slope + (n2 - 0.5) * 0.10 + mountain * 0.06 + exposure * 0.32 + rock_relief * 0.16 + (vnoise(p * 0.27 + 4.1) - 0.5) * 0.12);
	c = mix(c, rock, rocky);
	vec3 bump = mix(vec3(surface.x, 0.0, surface.y), rock_bump, rocky); // along the world's axes
	surface.z = mix(surface.z, rock_rough, rocky);
	surface.w = mix(surface.w, rock_cavity, rocky);
	// Talus under a wall is loose rock however gentle it lies.
	float talus = clamp(-UV2.y, 0.0, 1.0);
	if (talus > 0.0) c = mix(c, rock * (0.85 + 0.3 * n3), smoothstep(0.15, 0.55, talus + (n2 - 0.5) * 0.3 + (vnoise(p * 0.33) - 0.5) * 0.2) * (1.0 - rocky) * 0.9);
	// Swamps: darker, muddier ground.
	c = mix(c, c * vec3(0.72, 0.7, 0.62), biome_d.a * smoothstep(0.3, 0.7, n2 + 0.2));

	// Beaches.
	float sandy = smoothstep(0.3, 0.65, beach + (n2 - 0.5) * 0.25);
	vec3 sand = mix(vec3(0.800, 0.725, 0.520), vec3(0.700, 0.640, 0.470), n2) * mix(vec3(1.0), st_s.detail, 0.9);
	c = mix(c, sand, sandy * (1.0 - smoothstep(0.25, 0.5, slope)));
	// River and lake banks, from the waterline to ~0.5 m above it: dark mud, pale sand or gravel, or damp grass, changing
	// along the shore. (a wide, noisy threshold: COLOR.a is per vertex)
	float damp_noise = (n3 - 0.5) * 0.14 + (vnoise(p * 0.47 + 3.7) - 0.5) * 0.16;
	float damp = smoothstep(0.2, 0.5, COLOR.a + damp_noise) * (1.0 - submerged) * (1.0 - beach) * (1.0 - smoothstep(0.45, 0.7, slope));
	float patch_kind = vnoise(p * 0.045 + vec2(17.0, 3.0)), wetland = smoothstep(0.45, 0.75, biome_d.a);
	vec3 mud = vec3(0.30, 0.25, 0.18) * (0.9 + 0.2 * n3) * mix(1.0, dot(st_s.detail, vec3(0.333)), 0.5);
	vec3 shore = mix(c * vec3(0.62, 0.6, 0.55) + vec3(0.03, 0.025, 0.015), mud, smoothstep(0.26, 0.36, patch_kind));
	shore = mix(shore, ST_MEAN[ST_GRAVEL] * st_s.detail * 0.9, smoothstep(0.46, 0.56, patch_kind));
	shore = mix(shore, mix(vec3(0.66, 0.60, 0.45), vec3(0.55, 0.52, 0.44), n2) * mix(vec3(1.0), st_s.detail, 0.6), smoothstep(0.62, 0.72, patch_kind));
	shore = mix(shore, mix(mud * 0.8, c * vec3(0.55, 0.62, 0.45), smoothstep(0.4, 0.7, patch_kind)), wetland);
	c = mix(c, shore, damp);
	// Ground the player dug or raised: bare soil.
	float loose = max(max(damp, submerged), max(sandy, smoothstep(0.05, 0.35, UV2.y))) * (1.0 - rocky);
	bump = mix(bump, vec3(st_s.surface.x, 0.0, st_s.surface.y), loose);
	surface.zw = mix(surface.zw, st_s.surface.zw, loose);
	vec3 soil = mix(vec3(0.36, 0.28, 0.19), vec3(0.45, 0.36, 0.25), n3) * (0.55 + 0.45 * dot(st_s.detail, vec3(0.333)) + 0.3 * (st_s.height - 0.25));
	c = mix(c, soil, smoothstep(0.05, 0.35, max(UV2.y, 0.0) + (n2 - 0.5) * 0.08));
	// Beds under water; in wetlands dark peat with sunken leaves.
	vec3 bed = mix(vec3(0.360, 0.340, 0.260), vec3(0.450, 0.420, 0.330), n2) * st_s.detail;
	if (wetland > 0.0) {
		vec3 peat = mix(vec3(0.15, 0.115, 0.075), vec3(0.24, 0.20, 0.13), n2) * (0.85 + 0.3 * n3);
		vec2 leaf_cell = floor(p * 3.0);
		peat = mix(peat, mix(vec3(0.42, 0.26, 0.11), vec3(0.30, 0.30, 0.13), hash(leaf_cell + 7.0)), step(0.82, hash(leaf_cell)) * step(0.35, hash(floor(p * 9.0))) * 0.8);
		bed = mix(bed, peat, wetland);
	}
	c = mix(c, bed, submerged);

	// Snow, patchy at its edge; steep rock breaks through.
	float snow = smoothstep(0.25, 0.75, biome_a.a + (n1 - 0.5) * 0.35) * (1.0 - smoothstep(0.42, 0.62, slope + (n2 - 0.5) * 0.12));
	c = mix(c, vec3(0.93, 0.94, 0.96), snow);
	c *= 0.92 + 0.16 * n3;
	vec3 map_colour = vec3(floor(map_packed / 65536.0), mod(floor(map_packed / 256.0), 256.0), mod(map_packed, 256.0)) / 255.0;
	c = mix(c, map_colour, biome_debug * 0.85);
	if (show_grid) {
		vec2 g = abs(fract(p / 64.0) - 0.5);
		if (max(g.x, g.y) > 0.495) c = vec3(0.1, 0.8, 0.8);
	}

	// Rain darkens the ground and gives rock and bare earth a sheen, in patches as it dries.
	float wet = smoothstep(0.1, 0.6, rain_wetness.x + (vnoise(p * 0.35 + 11.0) - 0.5) * 0.3) * step(0.001, rain_wetness.x) * (1.0 - snow) * (1.0 - submerged);
	float glossy = max(rocky, max(damp, loose));
	ALBEDO = pow(max(c, vec3(0.0)), vec3(2.2)) * mix(1.0, mix(0.72, 0.5, glossy), wet);
	ROUGHNESS = mix(mix(surface.z, 0.6, snow), mix(0.75, 0.38, glossy), wet);
	ROUGHNESS = mix(ROUGHNESS, 0.5, damp * 0.6);
	SPECULAR = 0.35;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(world_normal + bump * mix(1.0, 0.7, far) * (1.0 - snow * 0.85)), 0.0)).xyz);
	AO = mix(1.0, surface.w, 0.8 * (1.0 - snow));
	AO_LIGHT_AFFECT = 0.25;

	// Lava is a sheet of its own (LavaVeins.gdshader). Under it the ground is dark rock; from afar, beyond the sheets (~2 km),
	// the hot ground glows as a whole.
	if (lava_frame.w > 0.0) {
		vec2 lm = (world.xz - lava_frame.xy) / lava_frame.z + 0.5;
		if (lm.x > 0.0 && lm.y > 0.0 && lm.x < 1.0 && lm.y < 1.0) {
			vec2 lv = textureLod(lava_map, lm, 0.0).rg;
			float lava = max(lv.x, lv.y), under = smoothstep(0.3, 0.6, lava);
			ALBEDO = mix(ALBEDO, vec3(0.02, 0.018, 0.016), under);
			ROUGHNESS = mix(ROUGHNESS, 0.9, under);
			vec3 hot = mix(vec3(0.65, 0.05, 0.005), vec3(1.0, 0.5, 0.1), smoothstep(0.25, 0.95, lv.x));
			EMISSION = hot * max(lv.x, lv.y * 0.7) * 2.6 * smoothstep(1500.0, 2500.0, dist);
		}
	}
}

#define LIT_WORLD world
#define LIT_UNDER max(under_water, under_water > 0.95 ? water_surface - world.y : 0.0)
#include "res://Game/Rewrite/Light.gdshaderinc"
