// The sea's long waves, and the surf where they reach a beach (after Salt & Timber). Waves.cs works out the same heights,
// so whoever swims rides what is drawn. All patterns are fixed to the world and repeat in 1,024 m (world_origin).
global uniform vec4 swell_phase; // of the four waves at the scene's origin, radians
global uniform float sea_state;  // how high the wind has built the sea: 0.5 calm … 3 storm

const vec4 SWELL[4] = { vec4(0.864, 0.503, 38.0, 0.26), vec4(0.419, 0.908, 23.0, 0.13), vec4(0.941, -0.339, 13.0, 0.065), vec4(0.704, 0.710, 7.5, 0.03) };
const float SURF_PERIOD = 4000.0 / 571.0; // seconds between waves (divides wind_time's wrap)
const float K = TAU / 1024.0;

// Height, then its slope along x and z, at a scene position.
vec3 swell(vec2 p) {
	vec3 sum = vec3(0.0);
	for (int i = 0; i < 4; i++) {
		float k = TAU / SWELL[i].z, at = k * dot(SWELL[i].xy, p) + swell_phase[i];
		sum += SWELL[i].w * vec3(sin(at), k * cos(at) * SWELL[i].xy);
	}
	return sum * sea_state;
}

// How much of it gets here: none over shallows, little in bays.
float swell_share(float depth, float exposure) { return smoothstep(1.5, 11.0, depth) * mix(0.2, 1.0, exposure); }

// The shore at a point: metres out to sea (counted as if every beach sank by a twentieth, so crests follow the depth), and
// how open it lies. Steep and rocky coasts have no surf.
vec2 shore_of(vec3 coast, float depth) {
	float slope = length(coast.xy);
	return vec2(depth * 20.0, coast.z * smoothstep(0.0005, 0.004, slope) * (1.0 - smoothstep(0.12, 0.3, slope)));
}

// Waves slow down in the shallows, so they close up there. Grows by one with every wave that passes. p: world position.
float surf_phase(vec2 p, float off) {
	float wobble = 0.28 * sin(p.x * K * 4.0 + 1.3 * sin(p.y * K * 2.0)) + 0.22 * sin(p.y * K * 5.0 + 1.7 * sin(p.x * K * 3.0));
	return (wind_time + 3.89 * sqrt(max(off, 0.0) + 8.0)) / SURF_PERIOD + wobble;
}

// How tall wave n is before the bottom limits it. No two are the same, nor is one all along its crest.
float surf_size(vec2 p, float n, float open) {
	return 0.65 * open * mix(0.6, 1.0, clamp(sea_state, 0.0, 2.0)) * (0.45 + 0.55 * fract(n * 0.618034)) * (0.75 + 0.25 * sin(p.x * K * 6.0 + p.y * K * 7.0 + n * 2.4));
}

// foam: x fresh and white, y the lace it leaves behind.
float surf(vec2 p, vec2 shore, float depth, out vec2 foam) {
	foam = vec2(0.0);
	float off = shore.x, open = shore.y;
	if (open < 0.02 || off > 130.0 || off < -45.0) return 0.0;
	float phase = surf_phase(p, off), n = floor(phase), since = phase - n; // 0 on the crest, growing behind it
	float limit = 0.6 * max(depth, 0.0), far = 1.0 - smoothstep(70.0, 130.0, off);
	float here = surf_size(p, n, open) * far, next = surf_size(p, n + 1.0, open) * far;
	float steep = 1.0 - smoothstep(12.0, 60.0, off);
	float back = pow(max(1.0 - since / 0.85, 0.0), mix(1.3, 2.0, steep)), front = smoothstep(mix(0.45, 0.84, steep), 1.0, since);
	float tall = min(here, limit), coming = min(next, limit);
	float y = tall * back + coming * front - 0.22 * mix(tall, coming, since);
	float broke = smoothstep(0.7, 1.1, here / max(limit, 0.02)), breaks = smoothstep(0.7, 1.1, next / max(limit, 0.02));
	foam.x = max(broke * (1.0 - smoothstep(0.0, 0.10, since)), breaks * smoothstep(0.90, 0.98, since));
	foam.y = broke * exp(-since * 3.0);
	foam *= smoothstep(0.03, 0.12, max(tall, coming));
	// Up the sand quickly, back slowly.
	float last = surf_phase(p, 0.0), m = floor(last), q = last - m;
	float run = q < 0.3 ? sin(q / 0.3 * 1.5708) : 0.5 + 0.5 * cos((q - 0.3) / 0.7 * 3.14159);
	float ragged = 0.018 * open * (sin(p.x * K * 147.0 + m * 1.7) + sin(p.y * K * 179.0 - m * 2.3) + 0.5 * sin((p.x + p.y) * K * 375.0 + m));
	y += (0.3 * surf_size(p, m, open) + ragged) * run * exp(-max(off, 0.0) / 9.0) * (1.0 - smoothstep(25.0, 45.0, -off));
	foam.y = max(foam.y, (1.0 - smoothstep(2.0, 14.0, off)) * exp(-q * 2.4) * 0.7 * smoothstep(0.1, 0.5, open));
	return y;
}
