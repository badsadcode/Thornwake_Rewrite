// All water: the sea, and with FRESH defined rivers, lakes and the local simulation's water. After Salt & Timber's
// water.gdshaderinc. One look: what lies below shows through, bent by the ripples and swallowed by depth; mountains and
// trees mirror in it; foam only where water breaks.
// The mesh (TileBuilder.BuildWater, LocalWaterView): COLOR = (depth / 20 m, kind: sea 0, river ⅓, lake ⅔, pond 1, river water
// carried out to sea, edge fade), UV = current (m/s), UV2 = the biome's tint (packed colour, strength), CUSTOM0 = the sea bed's
// uphill slope (x, z), openness to the sea, and depth (sea) or the wind's reach over it in metres (lakes and rivers).
// Ripples: three layers of one texture, all travelling with the wind (Atmosphere.cs moves them, `ripple_…`): never against
// each other, which looked like water rocking on the spot.
#include "res://Game/Rewrite/Common.gdshaderinc"
#include "res://Game/Rewrite/Waves.gdshaderinc"

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D waves : filter_linear_mipmap_anisotropic, repeat_enable; // slope in rg, height in b
global uniform vec4 ripple_near; // how far the layers of ~9 m (xy) and ~23 m (zw) have moved, in tiles
global uniform vec2 ripple_far;  // and of ~93 m
global uniform vec3 water_light; // colour of the deep, seen from below
global uniform vec4 wind;        // y: strength, 1 = 8 m/s
#ifdef FRESH
const vec3 ABSORPTION = vec3(0.55, 0.23, 0.28), SCATTER = vec3(0.0036, 0.0100, 0.0065);
#else
const vec3 ABSORPTION = vec3(0.42, 0.11, 0.085), SCATTER = vec3(0.0016, 0.0085, 0.0100);
#endif
const vec3 MUDDY = vec3(0.030, 0.026, 0.014);

varying vec3 world;       // scene position
varying float share;      // of the swell
varying flat vec4 tint;
#ifdef FRESH
varying vec2 current;     // metres a second
varying float lake;       // 1 in lakes
varying float reach;      // metres of open water for the wind
uniform vec4 river_rocks[32]; // stones standing in the water: x, z, radius
uniform int river_rock_count = 0;
#else
varying vec4 coast;
#endif

vec4 unpack_tint(vec2 packed) {
	float p = floor(packed.x + 0.5);
	return vec4(floor(p / 65536.0), floor(mod(p, 65536.0) / 256.0), mod(p, 256.0), packed.y * 255.0) / 255.0;
}

void vertex() {
	world = VERTEX;
	tint = unpack_tint(UV2);
#ifdef FRESH
	current = UV;
	lake = smoothstep(0.45, 0.6, COLOR.g);
	reach = CUSTOM0.w;
	share = 0.0;
#else
	coast = CUSTOM0;
	float dist = distance(VERTEX, viewer);
	share = swell_share(coast.w, coast.z) * (1.0 - smoothstep(500.0, 1500.0, dist));
	vec2 foam;
	VERTEX.y += swell(VERTEX.xz).x * share;
	// Far away the sheet is too coarse for surf. There only its light and foam are drawn.
	if (dist < 170.0) VERTEX.y += surf(world.xz + world_origin, shore_of(coast.xyz, coast.w), coast.w, foam) * (1.0 - smoothstep(90.0, 170.0, dist));
	world = VERTEX;
#endif
}

// p: world position. n = 1024 / tile size, a whole number, so the pattern goes on where the origin wraps.
vec4 waves_at(vec2 p, float n) { return texture(waves, p * (n / 1024.0)); }

vec2 wave_slope(vec2 p) {
	vec2 s = texture(waves, p * (114.0 / 1024.0) - ripple_near.xy).rg - 0.5;
	s += texture(waves, p.yx * (45.0 / 1024.0) - ripple_near.wz).gr - 0.5;
	s += (texture(waves, p * (11.0 / 1024.0) - ripple_far).rg - 0.5) * 1.2;
	return s;
}

vec3 view_position(vec2 uv, mat4 inverse_projection) {
	vec4 p = inverse_projection * vec4(uv * 2.0 - 1.0, max(textureLod(depth, uv, 0.0).r, 1e-7), 1.0);
	return p.xyz / p.w;
}

#ifdef FRESH
// Something carried by the current. It cannot simply scroll: where the current turns or slows down that would tear it
// apart, so two copies slide a little way and take turns.
vec4 carried(vec2 p, float n, vec2 way, float cycle) {
	float a = fract(wind_time / cycle), b = fract(a + 0.5), s = n / 1024.0;
	return mix(texture(waves, (p - way * (a - 0.5) * cycle) * s), texture(waves, (p - way * (b - 0.5) * cycle) * s + 0.37), abs(a * 2.0 - 1.0));
}

// Stones in a river: water piles up in front of them, slides off to both sides and tumbles behind.
// ring: foam that hugs them. churn: broken foam behind them.
void around_rocks(vec2 p, vec2 stream, float wobble, inout vec2 slope, out float ring, out float churn) {
	ring = 0.0; churn = 0.0;
	float speed = length(stream);
	vec2 way = speed > 0.02 ? stream / speed : vec2(1.0, 0.0), side = vec2(-way.y, way.x);
	float press = smoothstep(0.1, 1.6, speed);
	for (int i = 0; i < river_rock_count; i++) {
		vec2 to = p - river_rocks[i].xy;
		float r = river_rocks[i].z, far = r * 7.0 + 0.8;
		if (dot(to, to) > far * far) continue;
		float d = length(to), gap = d - r * 0.9, a = dot(to, way) / r, c = dot(to, side) / r; // downstream and across, in radii
		float front = clamp(-dot(to, way) / max(d, 0.01), 0.0, 1.0);
		float broad = (0.05 + 0.10 * press + 0.05 * min(r, 1.0)) * (1.0 + 1.3 * front * press) * (0.7 + 0.8 * wobble);
		ring = max(ring, (1.0 - smoothstep(broad * 0.25, broad, gap)) * mix(0.35, 0.8, press));
		// Two arms that open downstream, and tumbling water between them.
		float after = max(a, 0.0), behind = smoothstep(-0.1, 0.7, a), narrow = mix(0.50, 0.24, press);
		float arm = exp(-pow((abs(c) - 0.95 - after * narrow) / (0.22 + after * 0.07), 2.0)) * smoothstep(-0.5, 0.3, a) * exp(-after * mix(0.7, 0.26, press));
		float core = exp(-c * c / (0.55 + after * 0.10)) * behind * exp(-after * mix(0.6, 0.24, press));
		float ends = 1.0 - smoothstep(4.5, 6.8, d / r);
		churn = max(churn, max(arm * 0.85, core * 0.9) * ends * smoothstep(0.06, 0.7, speed));
		// A cushion in front, a hollow behind, and waves that stand off the shoulders.
		float lift = min(r, 0.8) * press * ends * 0.55;
		slope += way * lift * (front * exp(-max(gap, 0.0) / (r * 0.5)) - 0.7 * core * cos(after * 3.2));
		slope += side * sign(c) * lift * arm * 0.9;
	}
}
#endif

void fragment() {
	vec2 at = world.xz + world_origin;
	float dist = distance(world, viewer);
	// Cat's paws: patches of rougher water, wandering with the wind.
	float gust = texture(cloud_map, at * (1.0 / 1024.0) - ripple_far).g, blow = clamp(wind.y, 0.0, 2.0);
	float strength = mix(0.10, 0.30, smoothstep(0.3, 0.65, gust)) * mix(0.55, 1.25, blow * 0.6) / (1.0 + dist / 900.0);
	vec3 position = VERTEX, bed_seen = view_position(SCREEN_UV, INV_PROJECTION_MATRIX);
	float film = world.y - (INV_VIEW_MATRIX * vec4(bed_seen, 1.0)).y; // down to what stands or lies behind the surface here
	if (film < 0.0) film = 20.0; // (something far off seen across it)
#ifdef FRESH
	float speed = length(current), rapid = smoothstep(1.1, 2.6, speed) * (1.0 - lake), moving = smoothstep(0.05, 0.4, speed);
	vec4 small = carried(at, 330.0, current, 4000.0 / 1818.0), large = carried(at.yx, 114.0, current.yx, 4000.0 / 1176.0);
	// Foam is drawn out along the current.
	vec2 along = current / max(speed, 0.3) * 0.55;
	vec4 lacy = (carried(at.yx, 539.0, current.yx, 4000.0 / 2353.0) + carried((at + along).yx, 539.0, current.yx, 4000.0 / 2353.0) + carried((at - along).yx, 539.0, current.yx, 4000.0 / 2353.0)) / 3.0;
	// The wind needs room to raise ripples: a pond stays nearly a mirror.
	float room = mix(0.25, 1.0, smoothstep(15.0, 500.0, reach));
	vec2 slope = wave_slope(at) * strength * room * mix(1.0, 0.35, moving);
	slope += ((small.rg - 0.5) * 0.30 + (large.gr - 0.5) * 0.35) * moving * (0.35 + 0.9 * rapid) / (1.0 + dist / 150.0);
	// Over stones quick water stands in waves that stay where they are.
	slope += (waves_at(at, 186.0).rg - 0.5) * rapid * 0.8 / (1.0 + dist / 200.0);
	float ring = 0.0, churn = 0.0;
	if (dist < 130.0 && lake < 0.5) around_rocks(world.xz, current, small.b, slope, ring, churn);
	float shown = smoothstep(0.0, 0.05, film); // where the ground comes through, nothing is left to mirror
#else
	vec2 slope = wave_slope(at) * strength + swell(world.xz).yz * share;
	float broad = texture(waves, at * (193.0 / 1024.0) - ripple_near.xy * 0.5).b, fine = texture(waves, at.yx * (731.0 / 1024.0) - ripple_near.wz).b;
	vec2 breakers = vec2(0.0), unused, shore = shore_of(coast.xyz, coast.w);
	float steep = length(coast.xy);
	if (shore.y > 0.02 && shore.x < 130.0 && dist < 2500.0) {
		vec2 out_to_sea = -coast.xy / max(steep, 1e-5), step_off = vec2(0.4 * steep * 20.0, 0.0);
		float rise = surf(at + out_to_sea * 0.4, shore + step_off, coast.w + 0.4 * steep, unused) - surf(at - out_to_sea * 0.4, shore - step_off, coast.w - 0.4 * steep, unused);
		slope += out_to_sea * clamp(rise / 0.8, -1.0, 1.0) * (1.0 - smoothstep(250.0, 700.0, dist));
		surf(at, shore, coast.w, breakers);
	}
	float shown = 1.0;
#endif
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	if (viewer.y < water_surface) {
		// Looking up from below: a round window onto the sky and shore, and around it the deep mirrored.
		vec3 up = normalize((VIEW_MATRIX * vec4(normalize(vec3(-slope.x * 1.6, 1.0, -slope.y * 1.6)), 0.0)).xyz);
		float window = smoothstep(0.62, 0.74, clamp(dot(-VIEW, up), 0.0, 1.0)); // light bends too far to get out at more than 49 degrees
		vec3 above = textureLod(screen, clamp(SCREEN_UV + slope * 0.35, vec2(0.002), vec2(0.998)), 0.0).rgb;
		EMISSION = mix(water_light * 0.8, above * vec3(0.55, 0.9, 0.9), window);
		ALBEDO = vec3(0.0);
		NORMAL = -NORMAL;
		ROUGHNESS = 1.0;
		SPECULAR = 0.0;
	} else {
		// What lies below, bent by the waves, swallowed by depth.
		float straight = -bed_seen.z + position.z;
		vec2 bent = clamp(SCREEN_UV - slope * vec2(1.0, -1.0) * 0.25 * clamp(straight, 0.0, 1.0) / max(1.0, dist * 0.08), vec2(0.001), vec2(0.999));
		vec3 bed = view_position(bent, INV_PROJECTION_MATRIX);
		if (bed.z > position.z) { bent = SCREEN_UV; bed = bed_seen; }
		float path = min(distance(bed, position), 400.0), murk = COLOR.b;
		vec3 absorb = mix(ABSORPTION, vec3(0.7, 0.75, 0.95), murk * 0.7);
		// The biome's own water: its colour swallows less of itself.
		absorb = mix(absorb, max(vec3(1.0) - tint.rgb, vec3(0.05)) * 0.9, tint.a * 0.7);
		vec3 pass = exp(-absorb * path);
		float fresnel = 0.02 + 0.98 * pow(1.0 - max(dot(NORMAL, VIEW), 0.0), 5.0);
		vec3 glow = mix(mix(SCATTER, MUDDY, murk * 0.7), pow(tint.rgb, vec3(2.2)) * 0.05, tint.a * 0.7);
		EMISSION = textureLod(screen, bent, 0.0).rgb * pass * (1.0 - fresnel * shown);
		ALBEDO = glow * (1.0 - pass);

#ifdef FRESH
		float threads = carried(at.yx, 1234.0, current.yx, 4000.0 / 3077.0).b;
		float lace = lacy.b * 0.40 + small.b * 0.25 + threads * 0.35, stones = waves_at(at, 157.0).b * 0.6 + waves_at(at.yx, 60.0).b * 0.4;
		float white = rapid * (0.12 + 0.55 * smoothstep(0.40, 0.62, stones)) + smoothstep(2.4, 4.2, speed) * 0.28;
		white = max(white, (1.0 - smoothstep(0.02, 0.22, film)) * (0.12 * moving + 0.5 * rapid));
		// Behind stones the foam is torn to threads and drifts away; right at them it is dense.
		white = max(white, min(churn * 1.5, 0.95));
		float foam = smoothstep(0.0, 0.20, lace - mix(0.72, 0.33, clamp(white, 0.0, 1.0))) * smoothstep(0.0, 0.3, white);
		foam = max(foam, ring * smoothstep(0.22, 0.62, lace * 0.75 + ring * 0.42) * 0.95);
		float thin = smoothstep(0.0, 0.05, film);
		foam *= thin;
#else
		// What the surf leaves is torn to lace, and where water runs out over sand it has a bright, ragged edge.
		float lace = broad * 0.45 + fine * 0.55;
		// A crest does not break all along at once.
		float crest = floor(surf_phase(at, shore.x) + 0.2);
		float stretch = texture(waves, at * (14.0 / 1024.0) + crest * vec2(0.37, 0.61)).b * 0.6 + texture(waves, at.yx * (45.0 / 1024.0) + crest * vec2(0.71, 0.13)).b * 0.4;
		breakers *= mix(vec2(0.08, 0.4), vec2(1.0), smoothstep(0.40, 0.58, stretch));
		float foam = smoothstep(0.0, 0.25, lace - mix(0.80, 0.22, breakers.x)) * smoothstep(0.0, 0.2, breakers.x);
		foam = max(foam, 0.85 * smoothstep(0.0, 0.22, lace - mix(0.72, 0.30, breakers.y)) * smoothstep(0.0, 0.15, breakers.y));
		float edge = (1.0 - smoothstep(0.01, 0.07, film + (fine - 0.5) * 0.05)) * mix(0.10, 0.75, shore.y);
		foam = max(foam, edge * smoothstep(0.30, 0.55, lace + edge * 0.15));
		// Whitecaps on the crests of a rough sea.
		float top = swell(world.xz).x / max(sea_state, 0.1);
		foam = max(foam, share * smoothstep(1.4, 2.6, sea_state) * smoothstep(0.12, 0.4, top) * smoothstep(0.58, 0.72, lace) * (1.0 - smoothstep(300.0, 900.0, dist)));
		// It thins out to nothing instead of ending where the ground comes through.
		float thin = smoothstep(0.0, 0.02, film - fine * 0.012);
		foam *= thin;
#endif
		ALBEDO = mix(ALBEDO, vec3(0.75), foam);
		EMISSION *= 1.0 - foam;

		// Mountains and trees mirrored from the screen; the sky fills in where the ray leaves it.
		vec3 calm = normalize((VIEW_MATRIX * vec4(normalize(mix(vec3(0.0, 1.0, 0.0), n, 0.45)), 0.0)).xyz);
		vec3 ray = reflect(-VIEW, calm);
		float stride = max(dist * 0.03, 0.4), t = stride * 0.8, before = 0.0;
		vec4 mirrored = vec4(0.0);
		for (int i = 0; i < 28; i++) {
			vec3 p = position + ray * t;
			vec4 clip = PROJECTION_MATRIX * vec4(p, 1.0);
			vec2 uv = clip.xy / clip.w * 0.5 + 0.5;
			if (clip.w <= 0.0 || any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) break;
			float behind = view_position(uv, INV_PROJECTION_MATRIX).z - p.z;
			if (behind > 0.0 && behind < stride * 3.0 + t * 0.25) {
				// Close in on where the ray went in, or the steps would show as bands.
				float a = before, b = t;
				for (int k = 0; k < 4; k++) {
					float m = (a + b) * 0.5;
					vec3 q = position + ray * m;
					vec4 c = PROJECTION_MATRIX * vec4(q, 1.0);
					vec2 there = c.xy / c.w * 0.5 + 0.5;
					if (view_position(there, INV_PROJECTION_MATRIX).z > q.z) { b = m; uv = there; } else a = m;
				}
				vec2 rim = smoothstep(vec2(0.0), vec2(0.12), uv) * smoothstep(vec2(0.0), vec2(0.06), 1.0 - uv);
				mirrored = vec4(textureLod(screen, uv, 1.0).rgb, rim.x * rim.y);
				break;
			}
			before = t;
			t += stride;
			stride *= 1.17;
		}
		RADIANCE = mirrored * thin;
		ROUGHNESS = mix(0.06 + 0.12 * smoothstep(100.0, 3000.0, dist), 0.8, foam);
		SPECULAR = 0.25 * thin;
	}
	METALLIC = 0.0;
	ALPHA = COLOR.a;
}

void light() {
	float shade = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? cloud_shadow(world) : 1.0);
	DIFFUSE_LIGHT += max(dot(NORMAL, LIGHT), 0.0) * shade * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, max(ROUGHNESS, 0.12)) * shade * LIGHT_COLOR * SPECULAR_AMOUNT;
}
