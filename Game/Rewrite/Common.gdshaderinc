#ifndef COMMON_INC
#define COMMON_INC
// Shared by everything that stands in the sun: the clouds' shadows, the light under water, the highlight.
// After Salt & Timber's common.gdshaderinc. Everything here is set once a frame by Atmosphere.cs.
//
// The scene's origin moves with the player (in steps of 64 m), so nothing may be drawn from bare scene coordinates:
// add cloud_offset (wrapped at CLOUD_TILE) or world_origin (wrapped at 1,024 m) and use patterns that repeat in that.
global uniform vec3 viewer;         // camera position; also right in shadow passes, where the engine's is the light's
global uniform vec3 sun_direction;  // towards the sun, or the moon at night
global uniform float wind_time;     // seconds, wraps at 4,000
global uniform vec2 cloud_offset;   // scene origin + the clouds' drift
global uniform float cloud_cover;
global uniform float cloud_base;    // height of the clouds' flat bottoms
global uniform float cloud_here;    // what the clouds leave of the sun at the viewer; the sun's own energy already has it
global uniform vec2 world_origin;   // the scene's origin in the world, wrapped at 1,024 m
global uniform float water_surface; // height of the water at the viewer
global uniform sampler2D cloud_map : repeat_enable, filter_linear_mipmap; // r: where clouds stand, g: broad noise

const float CLOUD_THICK = 1000.0;
const float CLOUD_TILE = 14000.0;

// How much cloud stands over a point, 0 to 1. The sky draws the same map, so shadows match the clouds.
float cloud_coverage(vec2 xz, float lod) {
	float shape = textureLod(cloud_map, (xz + cloud_offset) / CLOUD_TILE, lod).r;
	return smoothstep(1.0 - cloud_cover, 1.32 - cloud_cover, shape);
}

// Against the sun at the viewer (cloud_here), so that also objects with ordinary materials dim when a cloud passes.
float cloud_shadow(vec3 world) {
	vec3 d = sun_direction / max(sun_direction.y, 0.08);
	return (1.0 - 0.8 * cloud_coverage(world.xz + d.xz * (cloud_base + 250.0 - world.y), 1.0)) / cloud_here;
}

// The way to the sun as seen from under water, where its light comes in steeper.
vec3 under_sun() {
	vec2 flat_part = sun_direction.xz / 1.33;
	return vec3(flat_part.x, sqrt(max(1.0 - dot(flat_part, flat_part), 0.05)), flat_part.y);
}

// The net of light that waves throw on whatever lies `down` metres below them. 1 on average.
float caustics(vec2 xz, float down) {
	vec3 sun = under_sun();
	vec2 p = (xz + world_origin + sun.xz / sun.y * down) * (TAU * 15.0 / 64.0);
	p = mod(p, TAU) - 250.0;
	vec2 i = p;
	float c = 1.0, t = wind_time * (TAU * 456.0 / 4000.0);
	for (int n = 0; n < 4; n++) {
		float s = t * (1.0 - 3.5 / float(n + 1));
		i = p + vec2(cos(s - i.x) + sin(s + i.y), sin(s - i.y) + cos(s + i.x));
		c += 1.0 / length(vec2(p.x / (sin(i.x + s) / 0.005), p.y / (cos(i.y + s) / 0.005)));
	}
	c = pow(abs(1.17 - pow(c / 4.0, 1.4)), 8.0);
	// Sharp where it is shallow, washed out in the deep, and gone when the sun is.
	float shows = smoothstep(0.15, 0.9, down) * exp(-down * 0.03) * smoothstep(0.05, 0.3, sun_direction.y);
	return mix(1.0, 0.45 + 4.2 * min(c, 1.5), shows);
}

float ggx(vec3 n, vec3 v, vec3 l, float roughness) {
	vec3 h = normalize(v + l);
	float a = roughness * roughness, a2 = a * a;
	float nh = max(dot(n, h), 0.0), nl = max(dot(n, l), 0.0), nv = max(dot(n, v), 1e-4);
	float d = nh * nh * (a2 - 1.0) + 1.0;
	float g = 0.5 / mix(2.0 * nl * nv, nl + nv, a);
	float f = 0.04 + 0.96 * pow(1.0 - max(dot(l, h), 0.0), 5.0);
	return min(a2 / (PI * d * d) * g * f * nl, 8.0);
}
#endif
