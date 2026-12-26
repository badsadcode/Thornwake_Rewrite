// Small plants of the plant library (CoverPlants.cs): Salt & Timber's grass, ferns, flowers, reeds and water plants, real
// little meshes instead of crossed pictures. Drawn in batches at each level some plant in them may need; each plant keeps
// only its own level (as TreePlant.gdshader). Lit like the grass and sprites (Flora.gdshader), so they sit in the same light.
shader_type spatial;
render_mode cull_disabled, specular_disabled, diffuse_burley;
uniform sampler2D pixel_map : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
uniform float shown_from = 0.0; // metres, for a plant of the model's own size
uniform float shown_to = 1000000.0;
uniform float vanish = 120.0;   // metres: plants thin out one by one towards here
uniform float motion = 1.0;     // 0 floating, 1 in the wind, 2 under water
uniform float tint_share = 0.6; // how much of the ground's tint it takes
global uniform vec4 tree_camera;
global uniform float leaf_translucency;
global uniform vec4 sun_glow;
global uniform vec3 sun_dir_world;
global uniform vec4 wind;
global uniform vec2 rain_wetness;
global uniform vec4 rain_now;
#include "res://Game/Rewrite/WindSway.gdshaderinc"
varying vec3 world_position;
varying vec3 tint;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	mat3 m = mat3(MODEL_MATRIX);
	float scale2 = max(dot(m[1], m[1]), 0.000001), scale = sqrt(scale2);
	float away = distance(root, tree_camera.xyz), dist = away / scale;
	float random = fract(root.x * 7.31 + root.z * 3.17);
	float edge = vanish * mix(0.45, 1.0, random * random * 0.4 + random * 0.6);
	float size = 1.0 - smoothstep(edge * 0.8, edge, away);
	world_position = root;
	if (dist < shown_from || dist >= shown_to || size <= 0.0) VERTEX = vec3(0.0);
	else {
		vec3 local = VERTEX * size;
		vec3 at = (MODEL_MATRIX * vec4(local, 1.0)).xyz, offset = vec3(0.0);
		float phase = random * 6.2832;
		if (motion > 1.5) offset = vec3(sin(TIME * 0.7 + dot(root.xz, vec2(0.08, 0.05)) + phase * 0.4) * 0.12, 0.0, cos(TIME * 0.55 + phase) * 0.06) * UV2.x * scale;
		else if (motion > 0.5) {
			if (wind_sim()) offset = wind_bend(root.xz, phase, 0.6, 0.6 + 0.25 * random) * UV2.x;
			else offset = vec3(wind.x, 0.0, wind.z) * UV2.x * (0.03 + 0.09 * wind.y) * (0.65 + 0.35 * sin(TIME * 1.7 + phase));
		} else offset.y = sin(TIME * 0.9 + phase) * 0.01;
		VERTEX = local + offset * m / scale2;
		world_position = at + offset;
	}
	// Soft like a tuft, not like cards.
	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.65));
	vec3 t = INSTANCE_CUSTOM.rgb;
	tint = mix(vec3(1.0), t / max(dot(t, vec3(0.3, 0.59, 0.11)), 0.05), tint_share) * (0.88 + 0.24 * random);
}

void fragment() {
	vec4 texel = texture(pixel_map, UV);
	ALPHA = texel.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	vec3 colour = COLOR.rgb * texel.rgb * tint;
	if (rain_now.y > 0.5) colour *= 1.0 - 0.2 * smoothstep(0.2, 0.5, rain_wetness.x);
	ALBEDO = colour;
	ROUGHNESS = 1.0;
	// (the model's normals point up mostly: the same on both sides)
	BACKLIGHT = colour * vec3(0.9, 1.05, 0.6) * leaf_translucency * 0.45;
	float forward = pow(clamp(dot(normalize(world_position - CAMERA_POSITION_WORLD), sun_dir_world), 0.0, 1.0), 5.0);
	EMISSION = colour * vec3(0.95, 1.1, 0.5) * sun_glow.rgb * forward * leaf_translucency * 0.12;
}
