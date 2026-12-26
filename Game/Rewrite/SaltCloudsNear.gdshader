// Salt & Timber's clouds in front of the land (D310): the sky can only draw behind everything, so without this pass a cloud
// never hides a summit, and from above there are none below you. The same march as in SkySaltTimber.gdshader, stopped by the
// scene; over the land, and everything below the horizon. Under the deck, where no land reaches it, a pixel costs one comparison.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform;
#define SKY_LIGHT0_COLOR vec3(1.0)
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float fog_depth = 200.0; // (just past the volumetric fog's length: the veil the sky takes, as in CloudsNear.gdshader)
#include "res://Game/Rewrite/SkyCommon.gdshaderinc"
#include "res://Game/Rewrite/SaltClouds.gdshaderinc"

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
	vec4 near = INV_PROJECTION_MATRIX * vec4(VERTEX.xy, 1.0, 1.0);
	vec3 v = near.xyz / near.w;
	VERTEX = v * (fog_depth / max(-v.z, 1e-4));
}

void fragment() {
	float depth = textureLod(depth_tex, SCREEN_UV, 0.0).r;
	vec4 near = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 1.0, 1.0);
	vec3 dir = normalize((INV_VIEW_MATRIX * vec4(normalize(near.xyz / near.w), 0.0)).xyz);
	// Above the horizon the sky draws its own; below it this pass draws them all, for far water has no depth and would cover
	// the sky's clouds with a clear strip.
	if (depth <= 0.0 && dir.y >= 0.0) discard;
	vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float scene = depth <= 0.0 ? 1e9 : length(view.xyz / view.w), from, to;
	if (!through_deck(dir, scene, from, to)) discard;
	vec4 c = march(dir, scene, whole_air(dir), cloud_jitter(FRAGCOORD.xy, cloud_more.z), 48, cloud_state.z);
	c *= 1.0 - 0.95 * cloud_state.w; // (a storm's low deck hides them, as in the sky)
	if (c.a < 0.002) discard;
	ALBEDO = c.rgb / c.a;
	ALPHA = c.a;
	PREMUL_ALPHA_FACTOR = c.a;
}
