// Small plants of the plant library (CoverPlants.cs): Salt & Timber's grass, ferns, flowers, reeds and water plants, real
// little meshes instead of crossed pictures. Drawn in batches at each level some plant in them may need; each plant keeps
// only its own level (as TreePlant.gdshader). Lit as everything else (Light.gdshaderinc).
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D pixel_map : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
uniform float shown_from = 0.0; // metres, for a plant of the model's own size
uniform float shown_to = 1000000.0;
uniform float vanish = 120.0;   // metres: plants thin out one by one towards here
uniform float motion = 1.0;     // 0 floating, 1 in the wind, 2 under water
uniform float tint_share = 0.6; // how much of the ground's tint it takes
global uniform vec4 tree_camera;
global uniform vec4 wind;
global uniform vec2 rain_wetness;
#include "res://Game/Rewrite/WindSway.gdshaderinc"
varying vec3 world_position;
varying vec3 tint;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	mat3 m = mat3(MODEL_MATRIX);
	float scale2 = max(dot(m[1], m[1]), 0.000001), scale = sqrt(scale2);
	float away = distance(root, tree_camera.xyz), dist = away / scale;
	vec2 stands = rooted(root.xz);
	float random = fract(stands.x * 7.3125 + stands.y * 3.171875);
	float edge = vanish * mix(0.45, 1.0, random * random * 0.4 + random * 0.6);
	float size = 1.0 - smoothstep(edge * 0.8, edge, away);
	world_position = root;
	if (dist < shown_from || dist >= shown_to || size <= 0.0) VERTEX = vec3(0.0);
	else {
		vec3 local = VERTEX * size;
		vec3 at = (MODEL_MATRIX * vec4(local, 1.0)).xyz, offset = vec3(0.0);
		float phase = random * 6.2832;
		if (motion > 1.5) offset = vec3(sin(TIME * 0.7 + dot(stands, vec2(0.08, 0.05)) + phase * 0.4) * 0.12, 0.0, cos(TIME * 0.55 + phase) * 0.06) * UV2.x * scale;
		else if (motion > 0.5) offset = wind_bend(root.xz, phase, 0.6, 0.6 + 0.25 * random) * UV2.x;
		else offset.y = sin(TIME * 0.9 + phase) * 0.01;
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
	colour *= 1.0 - 0.2 * smoothstep(0.2, 0.5, rain_wetness.x);
	ALBEDO = colour;
	ROUGHNESS = 0.62;
	SPECULAR = 0.05;
}

#define LIT_WORLD world_position
#define LIT_LEAF 1.0
#include "res://Game/Rewrite/Light.gdshaderinc"
