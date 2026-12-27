// The sky, after Salt & Timber's: its colour worked out from sunlight scattering in the air, one deck of clouds marched
// through the cloud map that also throws their shadows, stars and the moon. All light in here is multiplied by the hour's
// exposure (Atmosphere.cs), like the sun's own, so torches and lava keep their strength day and night.
shader_type sky;
render_mode use_half_res_pass, use_debanding;
#include "res://Game/Rewrite/Common.gdshaderinc"

uniform sampler3D billows : repeat_enable, filter_linear;
uniform vec3 sun_true = vec3(0.0, 1.0, 0.0);   // the real sun, also below the horizon
uniform vec3 sun_color = vec3(1.0);            // light reaching the clouds (the sun's, at night the moon's)
uniform vec3 sky_light = vec3(0.3, 0.4, 0.6);  // and from the sky around them
uniform float exposure = 0.4;
uniform float night = 0.0;
uniform vec3 moon_direction = vec3(0.0, -1.0, 0.0);
uniform float moon_phase = 0.5;                // 0 new, 0.5 full
uniform mat3 star_turn = mat3(1.0);
uniform float overcast = 0.0;                  // 0 .. 1: the grey sheet of rain weather
uniform vec3 water_light;                      // open water, for the gap between sea bed and horizon when diving
uniform float under = 0.0;                     // 1 while diving
uniform float jitter_time = 0.0;               // moves only when a temporal filter averages it: otherwise it is grain that crawls

const float EARTH = 6360000.0, AIR = 6420000.0;
const vec3 RAYLEIGH = vec3(5.8e-6, 13.5e-6, 33.1e-6);
const vec3 OZONE = vec3(0.65e-6, 1.88e-6, 0.085e-6);
const float MIE = 6.0e-6;

float shell(vec3 p, vec3 d) {
	float b = dot(p, d), h = b * b - dot(p, p) + AIR * AIR;
	return h < 0.0 ? 0.0 : sqrt(h) - b;
}

vec3 loss(float h) {
	return RAYLEIGH * exp(-h / 8000.0) + OZONE * max(0.0, 1.0 - abs(h - 25000.0) / 15000.0) + MIE * 1.1 * exp(-h / 1200.0);
}

vec3 toward_sun(vec3 p, vec3 sun) {
	float ds = shell(p, sun) / 5.0;
	vec3 depth = vec3(0.0);
	for (int i = 0; i < 5; i++) depth += loss(max(length(p + sun * ds * (float(i) + 0.5)) - EARTH, 0.0)) * ds;
	return depth;
}

float phase_mie(float mu, float g) { return (1.0 - g * g) / (4.0 * PI * pow(1.0 + g * g - 2.0 * g * mu, 1.5)); }

vec3 atmosphere(vec3 dir) {
	vec3 sun = normalize(sun_true + vec3(0.0, 0.0, 1e-4)), eye = vec3(0.0, EARTH + 300.0, 0.0);
	dir = normalize(vec3(dir.x, max(dir.y, 0.003), dir.z));
	float far = shell(eye, dir), walked = 0.0, mu = dot(dir, sun);
	float gas_phase = 3.0 / (16.0 * PI) * (1.0 + mu * mu), dust_phase = phase_mie(mu, 0.78);
	vec3 depth = vec3(0.0), light = vec3(0.0);
	for (int i = 0; i < 14; i++) {
		// Shorter steps near the ground, where the air is.
		float a = (float(i) + 0.5) / 14.0, b = (float(i) + 1.0) / 14.0, ds = far * b * b - walked;
		walked += ds;
		vec3 p = eye + dir * far * a * a;
		float h = max(length(p) - EARTH, 0.0);
		vec3 gas = RAYLEIGH * exp(-h / 8000.0) * ds, here = loss(h) * ds;
		float dust = MIE * exp(-h / 1200.0) * ds;
		float lit = smoothstep(-0.12, 0.02, dot(normalize(p), sun) + sqrt(2.0 * h / EARTH)); // the Earth's own shadow
		light += exp(-(depth + here * 0.5) - toward_sun(p, sun)) * lit * (gas * gas_phase + dust * dust_phase);
		// This stands in for light that bounced more than once.
		light += exp(-depth) * lit * (gas + dust) * 0.022 * clamp(sun.y * 3.0 + 0.35, 0.0, 1.0) * vec3(0.75, 0.9, 1.0);
		depth += here;
	}
	return light * 22.0 * exposure + vec3(0.0072, 0.0132, 0.03) * night;
}

// p: scene position.
float cloud_density(vec3 p, float lod, bool fine) {
	float h = (p.y - cloud_base) / CLOUD_THICK;
	if (h <= 0.0 || h >= 1.0) return 0.0;
	// Flat bottoms, and only the thick middle of a cloud towers up.
	float body = cloud_coverage(p.xz, lod) * smoothstep(0.0, 0.1, h) - h * h * 1.1;
	if (body <= 0.0) return 0.0;
	// (an eleventh of the map, so the drift wraps without a jump)
	vec3 q = vec3(p.x + cloud_offset.x, p.y - cloud_base, p.z + cloud_offset.y) * (11.0 / CLOUD_TILE);
	float lumps = textureLod(billows, q, 0.0).r * 0.6 + textureLod(billows, q * 4.0 + 0.3, 0.0).r * 0.28;
	lumps += fine ? textureLod(billows, q * 11.0, 0.0).r * 0.12 : 0.05;
	return clamp((body - (1.0 - lumps) * mix(0.75, 0.45, h)) * 2.0, 0.0, 1.0);
}

vec4 clouds(vec3 eye, vec3 dir, vec3 behind, float jitter, int steps) {
	float rise = cloud_base - eye.y;
	if (cloud_cover < 0.02 || abs(dir.y) < 1e-4 || (dir.y < 0.012 && rise > 0.0)) return vec4(0.0);
	float a = rise / dir.y, b = (rise + CLOUD_THICK) / dir.y;
	float near = max(min(a, b), 0.0), far = min(max(a, b), near + 9000.0);
	if (near > 60000.0 || far <= near) return vec4(0.0);
	float ds = (far - near) / float(steps), mu = dot(dir, sun_direction);
	float phase = mix(phase_mie(mu, 0.75), phase_mie(mu, -0.15), 0.55) * 4.0 + 0.16;
	float through = 1.0;
	vec3 light = vec3(0.0);
	for (int i = 0; i < steps; i++) {
		vec3 p = eye + dir * (near + ds * (float(i) + jitter));
		float d = cloud_density(p, 0.0, true);
		if (d <= 0.0) continue;
		float shade = 0.0, reach = 60.0;
		vec3 q = p;
		for (int k = 0; k < 5; k++) { q += sun_direction * reach; shade += cloud_density(q, 1.0, false) * reach; reach *= 1.75; }
		shade *= 0.011;
		// Three octaves of ever softer light imitate scattering deep inside.
		float glow = exp(-shade) + 0.45 * exp(-shade * 0.3) + 0.22 * exp(-shade * 0.09);
		float h = (p.y - cloud_base) / CLOUD_THICK;
		vec3 color = sun_color * glow * phase * (1.0 - 0.6 * exp(-d * 9.0)) + sky_light * (0.45 + 0.75 * h);
		float absorbed = 1.0 - exp(-d * ds * 0.016);
		light += through * absorbed * color;
		through *= 1.0 - absorbed;
		if (through < 0.01) break;
	}
	float alpha = 1.0 - through;
	// Far clouds sink into the air in front of them, and end at 60 km.
	light = mix(light, behind * alpha, 1.0 - exp(-near / 21000.0));
	return vec4(light, alpha) * (1.0 - smoothstep(30000.0, 60000.0, near));
}

float hash13(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }

vec3 stars(vec3 dir) {
	vec3 p = (star_turn * dir) * 160.0, cell = floor(p);
	float h = hash13(cell + 200.0);
	if (h < 0.992) return vec3(0.0);
	vec3 at = cell + 0.3 + 0.4 * vec3(hash13(cell + 7.0), hash13(cell + 57.0), hash13(cell + 97.0));
	float size = (h - 0.992) * 125.0;
	return mix(vec3(1.0, 0.85, 0.7), vec3(0.75, 0.87, 1.0), hash13(cell + 31.0)) * smoothstep(0.35, 0.0, distance(p, at)) * size * size * 2.2;
}

// The moon's face, lit from where the sun is; w: how much it covers.
vec4 moon(vec3 dir) {
	float mu = dot(dir, moon_direction);
	const float RADIUS = 0.0105; // (twice the real one: the real one looks like a pinhead at this field of view)
	if (mu < cos(RADIUS * 1.4)) return vec4(0.0);
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), moon_direction)), up = cross(moon_direction, right);
	vec2 at = vec2(dot(dir, right), dot(dir, up)) / RADIUS;
	float r = length(at);
	float turn = moon_phase * TAU;
	vec3 n = vec3(at, sqrt(max(1.0 - r * r, 0.0)));
	float lit = smoothstep(-0.05, 0.15, dot(n, vec3(-sin(turn), 0.0, -cos(turn))));
	float seas = mix(0.55, 1.0, smoothstep(0.4, 0.56, textureLod(cloud_map, at * 0.11 + 0.37, 1.0).g));
	float edge = smoothstep(1.0, 0.94, r);
	return vec4(vec3(1.0, 0.97, 0.9) * lit * seas * 2.2, 1.0) * edge;
}

void sky() {
	vec3 air = atmosphere(EYEDIR);
	if (AT_HALF_RES_PASS) {
		float noise = fract(52.9829189 * fract(dot(FRAGCOORD.xy + jitter_time, vec2(0.06711056, 0.00583715))));
		vec4 c = AT_CUBEMAP_PASS ? vec4(0.0) : clouds(POSITION, EYEDIR, air, noise, 64);
		COLOR = c.rgb;
		ALPHA = c.a;
	} else {
		vec3 color = air;
		vec4 c;
		if (AT_CUBEMAP_PASS) c = clouds(vec3(POSITION.x, cloud_base - 1300.0, POSITION.z), EYEDIR, air, 0.5, 14);
		else {
			c = HALF_RES_COLOR;
			if (EYEDIR.y > -0.01) {
				float mu = dot(EYEDIR, sun_true), day = 1.0 - night;
				float over = smoothstep(-0.004, 0.004, EYEDIR.y);
				color += sun_color * day * over * (smoothstep(cos(0.0066), cos(0.0052), mu) * 120.0 + pow(max(mu, 0.0), 900.0) * 0.8);
				vec4 m = moon(EYEDIR) * over;
				color += stars(EYEDIR) * night * smoothstep(0.0, 0.2, EYEDIR.y) * (1.0 - m.a);
				color += m.rgb * mix(0.25, 1.0, night);
			}
		}
		color = color * (1.0 - c.a) + c.rgb;
		// Rain weather: a grey sheet under everything, a little lighter towards the horizon and never quite even.
		if (overcast > 0.001) {
			vec2 at = (EYEDIR.xz * 900.0 / max(EYEDIR.y, 0.05) + cloud_offset);
			float folds = AT_CUBEMAP_PASS ? 0.5 : textureLod(cloud_map, at / 7000.0, 0.0).g * 0.6 + textureLod(cloud_map, at / 2000.0, 0.0).g * 0.4;
			vec3 grey = vec3(dot(sky_light, vec3(0.3, 0.5, 0.2))) * vec3(0.93, 0.98, 1.06) * mix(0.75, 0.5, smoothstep(0.0, 0.5, EYEDIR.y));
			grey *= mix(1.0, 0.6 + 0.8 * folds, smoothstep(0.02, 0.2, EYEDIR.y));
			color = mix(color, grey, overcast);
		}
		COLOR = color;
		if (under > 0.5) COLOR = mix(water_light, COLOR, smoothstep(0.0, 0.01, EYEDIR.y));
	}
}
