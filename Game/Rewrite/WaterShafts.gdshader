// Light that falls through the waves and hangs in the water in shafts (after Salt & Timber). One sheet in front of the
// camera while it is under water: it follows every line of sight until it meets something and adds up how much sun the
// water along it gets.
shader_type spatial;
render_mode unshaded, blend_add, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;
#include "res://Game/Rewrite/Common.gdshaderinc"

uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec3 water_light;     // colour of the deep around the viewer
uniform float strength = 1.0;
const int STEPS = 28;
const float REACH = 42.0;     // metres

void vertex() { POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0); }

void fragment() {
	vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, max(textureLod(depth, SCREEN_UV, 0.0).r, 1e-5), 1.0); // nothing there is endlessly far
	vec3 seen = (INV_VIEW_MATRIX * vec4(p.xyz / p.w, 1.0)).xyz, eye = INV_VIEW_MATRIX[3].xyz, way = seen - eye;
	float far = length(way);
	way /= far;
	far = min(far, REACH);
	// From below, the surface is a mirror for whoever looks at it from the side, and a window for whoever looks straight up.
	float mirror = 0.85 * (1.0 - smoothstep(0.55, 0.75, way.y));
	vec3 sun = under_sun();
	// Steps grow with the distance. Each pixel starts a little further on than its neighbour, which hides them.
	float shift = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715)))), sum = 0.0, before = 0.0;
	for (int i = 0; i < STEPS; i++) {
		float t = (float(i) + shift) / float(STEPS);
		t = far * t * t;
		vec3 at = eye + way * t;
		float down = water_surface - at.y, whole = down < 0.0 ? mirror : 1.0;
		down = abs(down);
		vec2 top = at.xz + world_origin + sun.xz / sun.y * down;
		// Two patterns that drift through each other: where both let light in, there is a shaft.
		float a = textureLod(cloud_map, top * (33.0 / 1024.0) + wind_time * vec2(8.0, 5.0) / 4000.0, 0.0).g, b = textureLod(cloud_map, top.yx * (54.0 / 1024.0) - wind_time * vec2(7.0, 10.0) / 4000.0, 0.0).g;
		float shaft = smoothstep(0.52, 0.68, a * 0.5 + b * 0.5);
		sum += whole * shaft * exp(-t * 0.055 - down * 0.045) * (t - before) * smoothstep(0.0, 1.5, t);
		before = t;
	}
	// Water throws most of the light onwards, so they are brightest towards the sun.
	float towards = max(dot(way, sun), 0.0);
	ALBEDO = water_light * sum * strength * (0.22 + 0.70 * towards * towards * towards);
	ALPHA = 1.0;
}
