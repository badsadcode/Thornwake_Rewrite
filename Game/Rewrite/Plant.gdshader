// Placeholder plants (palms, cacti, dead trees, acacia, jungle giants, swamp cypress, dry shrubs, moss, vines):
// crisp pixel textures like the woodland pack, alpha-scissor cut-outs, both faces lit, gentle wind sway for leaves
// and hanging strands, and leaf translucency (light shining through leaves seen against the sun).
// Vertex COLOR.r = sway weight (0 at the trunk base … 1 at frond tips / strand ends).
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D pixel_map : source_color, filter_nearest_mipmap, repeat_enable;
uniform vec4 tint : source_color = vec4(1.0);
uniform float leaves = 0.0;  // 1: foliage (translucent)
uniform float sway = 0.0;    // wind sway amplitude (m at weight 1)
global uniform vec4 wind;
#include "res://Game/Rewrite/WindSway.gdshaderinc"
#include "res://Game/Rewrite/TreeFade.gdshaderinc"
varying vec3 world_position;

void vertex() {
	tree_lod_role = INSTANCE_CUSTOM.x; // detailed ↔ lighter model role (TreeFade.gdshaderinc)
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	if (sway > 0.0) {
		// Shrubs and leafy plants bend with the shared gusts (WindSway), slower than grass.
		vec3 origin = MODEL_MATRIX[3].xyz;
		float phase = dot(rooted(origin.xz), vec2(0.31, 0.23)), w = COLOR.r * COLOR.r;
		vec3 b = wind_bend(origin.xz, phase, sway * 4.0, 0.4 + 0.15 * fract(phase));
		VERTEX += inverse(mat3(MODEL_MATRIX)) * b * w;
		// Leaves rustle a little on their own.
		VERTEX.y += sin(TIME * 3.1 + phase + VERTEX.x * 2.0) * sway * 0.05 * w * wind_field.y;
	}
}

void fragment() {
	if (tree_fade_out(world_position, FRAGCOORD.xy, tree_ranges.x)) discard; // hand-over to impostors (placeholder trees)
	if (tree_lod_out(world_position, FRAGCOORD.xy)) discard; // detailed ↔ lighter model (placeholder trees)
	vec4 pixel = texture(pixel_map, UV) * tint;
	ALBEDO = pixel.rgb;
	ROUGHNESS = mix(0.9, 0.62, leaves);
	ALPHA = pixel.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	if (!FRONT_FACING) { NORMAL = -NORMAL; }
	SPECULAR = mix(0.18, 0.05, leaves);
}

#define LIT_WORLD world_position
#define LIT_LEAF leaves
#include "res://Game/Rewrite/Light.gdshaderinc"
