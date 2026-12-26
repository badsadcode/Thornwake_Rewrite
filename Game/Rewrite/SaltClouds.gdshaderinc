// Salt & Timber's air and clouds (D310), shared by its sky (SkySaltTimber.gdshader) and by the pass that draws the same
// clouds in front of the land (SaltCloudsNear.gdshader). Include after SkyCommon.gdshaderinc.
uniform sampler3D billows : filter_linear, repeat_enable; // (SaltAtmosphere.Billows)
uniform float exposure = 0.4;
uniform vec3 cloud_sun = vec3(1.0);          // light on the clouds (the sun's, at night the moon's)
uniform vec3 cloud_sun_dir = vec3(0.0, 1.0, 0.0);
uniform vec3 cloud_sky = vec3(0.3, 0.4, 0.6); // and from the sky around them
uniform float dark = 0.0;                     // 0 day, 1 night

const float GROUND_R = 6360000.0, AIR_R = 6420000.0;
const vec3 BLUE = vec3(5.8e-6, 13.5e-6, 33.1e-6); // Rayleigh scattering per metre at sea level
const vec3 OZONE = vec3(0.65e-6, 1.88e-6, 0.085e-6);
const float DUST = 6.0e-6;                        // Mie
const float THICK = 1000.0;                       // the deck, base to top (m)

float to_edge_of_air(vec3 p, vec3 d) {
	float b = dot(p, d), h = b * b - dot(p, p) + AIR_R * AIR_R;
	return h < 0.0 ? 0.0 : sqrt(h) - b;
}

// What one metre of air at height h takes out of the light, and (w) how much dust it holds.
vec3 air_at(float h, out float gas, out float dust) {
	gas = exp(-h / 8000.0); dust = exp(-h / 1200.0);
	return BLUE * gas + OZONE * max(0.0, 1.0 - abs(h - 25000.0) / 15000.0) + DUST * 1.1 * dust;
}

vec3 toward_sun(vec3 p, vec3 sun) {
	float ds = to_edge_of_air(p, sun) / 5.0, gas, dust;
	vec3 depth = vec3(0.0);
	for (int i = 0; i < 5; i++) depth += air_at(max(length(p + sun * ds * (float(i) + 0.5)) - GROUND_R, 0.0), gas, dust) * ds;
	return depth;
}

vec3 air_colour(vec3 dir, vec3 sun) {
	vec3 eye = vec3(0.0, GROUND_R + 300.0, 0.0);
	dir = normalize(vec3(dir.x, max(dir.y, 0.003), dir.z));
	float reach = to_edge_of_air(eye, dir), walked = 0.0, mu = dot(dir, sun);
	float gas_phase = 0.0596831 * (1.0 + mu * mu), dust_phase = vhg(mu, 0.78) / (4.0 * PI);
	vec3 depth = vec3(0.0), light = vec3(0.0);
	for (int i = 0; i < 14; i++) {
		// (short steps near the eye, where the air is thickest)
		float a = (float(i) + 0.5) / 14.0, b = (float(i) + 1.0) / 14.0;
		float ds = reach * b * b - walked, gas, dust;
		walked += ds;
		vec3 p = eye + dir * reach * a * a;
		float h = max(length(p) - GROUND_R, 0.0);
		vec3 loss = air_at(h, gas, dust) * ds;
		float lit = smoothstep(-0.12, 0.02, dot(normalize(p), sun) + sqrt(2.0 * h / GROUND_R)); // the Earth's own shadow
		vec3 through = exp(-(depth + loss * 0.5) - toward_sun(p, sun)) * lit;
		vec3 from_gas = BLUE * gas * ds;
		float from_dust = DUST * dust * ds;
		light += through * (from_gas * gas_phase + from_dust * dust_phase);
		// light that has bounced more than once
		light += exp(-depth) * lit * (from_gas + from_dust) * 0.022 * clamp(sun.y * 3.0 + 0.35, 0.0, 1.0) * vec3(0.75, 0.9, 1.0);
		depth += loss;
	}
	return light * 22.0;
}

// The deck at p (metres from the camera): the map says where and how tall, billows eat into its edges.
float deck(vec3 p, float coverage, float lod, bool fine) {
	float h = (p.y - cloud_more.w) / THICK;
	if (h <= 0.0 || h >= 1.0) return 0.0;
	vec2 at = cloud_state.xy + p.xz;
	float cover = smoothstep(1.0 - coverage, 1.32 - coverage, textureLod(cloud_tex, at / cloud_period, lod).r);
	float body = cover * smoothstep(0.0, 0.1, h) - h * h * 1.1; // flat bottoms; only thick middles tower up
	if (body <= 0.0) return 0.0;
	// (1/11 of the map, 1.27 km, so the drift wraps without a jump)
	vec3 q = vec3(at.x, p.y - cloud_more.w, at.y) * (11.0 / 14000.0);
	float lumps = textureLod(billows, q, 0.0).r * 0.6 + textureLod(billows, q * 4.0 + 0.3, 0.0).r * 0.28;
	lumps += fine ? textureLod(billows, q * 11.0, 0.0).r * 0.12 : 0.05;
	return clamp((body - (1.0 - lumps) * mix(0.75, 0.45, h)) * 2.0, 0.0, 1.0);
}

// Where a ray runs through the deck, up to the land in its way.
bool through_deck(vec3 dir, float scene, out float near, out float far) {
	float base = cloud_more.w;
	near = 0.0; far = 0.0;
	if ((base > 0.0 && dir.y < 0.012) || abs(dir.y) < 1e-4) return false;
	float a = base / dir.y, b = (base + THICK) / dir.y;
	near = max(min(a, b), 0.0); far = min(min(max(a, b), near + 9000.0), scene);
	return near < 60000.0 && far > near;
}

vec3 whole_air(vec3 dir) { return air_colour(dir, normalize(sun_true.xyz + vec3(0.0, 0.0, 1e-4))) * exposure + vec3(0.007, 0.013, 0.03) * dark; }

vec4 march(vec3 dir, float scene, vec3 behind, float jitter, int steps, float coverage) {
	float base = cloud_more.w, near, far;
	if (coverage < 0.001 || !through_deck(dir, scene, near, far)) return vec4(0.0);
	if (weather_frame.w > 0.5) coverage = mix(coverage, wmap(dir.xz * near).r, 0.85); // where the weather really is
	float ds = (far - near) / float(steps), mu = dot(dir, cloud_sun_dir);
	float phase = mix(vhg(mu, 0.75), vhg(mu, -0.15), 0.55) / PI + 0.16;
	float through = 1.0;
	vec3 light = vec3(0.0);
	for (int i = 0; i < steps; i++) {
		vec3 p = dir * (near + ds * (float(i) + jitter));
		float d = deck(p, coverage, 0.0, true);
		if (d <= 0.0) continue;
		float shade = 0.0, reach = 60.0;
		vec3 q = p;
		for (int k = 0; k < 5; k++) { q += cloud_sun_dir * reach; shade += deck(q, coverage, 1.0, false) * reach; reach *= 1.75; }
		shade *= 0.011;
		// Ever softer light from ever deeper inside.
		float glow = exp(-shade) + 0.45 * exp(-shade * 0.3) + 0.22 * exp(-shade * 0.09);
		float h = (p.y - base) / THICK;
		vec3 colour = cloud_sun * glow * phase * (1.0 - 0.6 * exp(-d * 9.0)) + cloud_sky * (0.45 + 0.75 * h);
		float taken = 1.0 - exp(-d * ds * 0.016);
		light += through * taken * colour;
		through *= 1.0 - taken;
		if (through < 0.01) break;
	}
	float alpha = 1.0 - through;
	// Far clouds sink into the air before them, and end at 60 km.
	light = mix(light, behind * alpha, 1.0 - exp(-near / 21000.0));
	return vec4(light, alpha) * (1.0 - smoothstep(30000.0, 60000.0, near));
}
