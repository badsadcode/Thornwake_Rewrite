// One shader for every standing tree of the plant library, at every level (docs/VEGETATION_MIGRATION.md).
// PlantField draws whole 64 m cells at each level some tree in them may need; the vertex shader below then keeps, tree
// by tree, only the level that is right for it and folds the others into one point (no triangle is left to draw).
// Neighbouring levels overlap for the last 8 % and swap pixel by pixel. Distances are measured from the main camera
// (tree_camera) in every pass, so shadows switch exactly like the picture.
// Mesh data (BadVeggies): COLOR = colour, UV2.x = how much the wind bends this vertex (0 at the root .. 1 at the top),
// UV2.y = flutter: 0 on wood, more on leaves.
// Lit like Canopy.gdshader, so these trees match the impostors, the grass and the rest of the world. Keep in step.
uniform sampler2D pixel_map : source_color, filter_linear_mipmap, repeat_enable;
uniform float shown_from = 0.0;    // metres, for a tree at scale 1; 0 = from the camera on
uniform float shown_to = 1000000.0;
// Tells ImpostorBake.gdshader to use the vertex colours (TreeImpostors.BakeMaterial).
uniform bool vertex_tint = true;
global uniform float leaf_translucency;
global uniform vec4 sun_glow;
global uniform vec3 sun_dir_world;
global uniform vec4 wind;
global uniform vec2 rain_wetness;
global uniform vec4 rain_now;
#include "res://Game/Rewrite/WindSway.gdshaderinc"
#define TREE_NO_LOD_ROLE
#include "res://Game/Rewrite/TreeFade.gdshaderinc"

varying vec3 world_position;
varying vec3 bark_at;              // where on the standing tree, metres (moves with nothing: bark never swims)
varying float leaf;                // 0 wood .. 1 leaf
varying flat vec2 swap;            // x: share of the pixels drawn while coming in, y: share given up while going out

const float SWAP = 0.08;

// How far the wind moves a vertex, in world metres (Canopy.gdshader's sway, weighted by the plant's own bend).
vec3 plant_wind(vec3 root, vec3 at, float bend, float flutter, float tall) {
	if (wind.y <= 0.0) return vec3(0.0);
	float phase = root.x * 0.13 + root.z * 0.17;
	float h = clamp(tall / 14.0, 0.0, 1.0);
	vec3 offset;
	if (wind_sim()) {
		vec3 b = wind_bend(root.xz, phase, 1.0, 0.2 + 0.08 * fract(phase));
		offset = vec3(b.x, 0.0, b.z) * bend * h * h * 2.6;
		offset += vec3(sin(TIME * 4.3 + phase + at.y * 0.7), 0.0, cos(TIME * 3.7 + phase + at.x * 0.5)) * 0.025 * wind_field.y * smoothstep(0.02, 0.15, flutter);
	} else {
		float sway = bend * h * h * (0.08 + 0.22 * wind.y) * (0.7 + 0.3 * wind.w);
		offset = vec3(wind.x, 0.0, wind.z) * sway * (0.65 + 0.35 * sin(TIME * (0.9 + 0.3 * wind.y) + phase));
	}
	return offset;
}

// Bark: streaks along the stem, or the dark dashes of a birch (pale wood).
vec3 plant_bark(vec3 colour, vec3 at, float seed) {
	float pale = smoothstep(0.35, 0.5, dot(colour, vec3(0.333)));
	float around = at.x + at.z * 0.7;
	float streaks = ws_noise(vec2(around * 13.0, at.y * 2.2) + seed * 37.0);
	float dashes = ws_noise(vec2(around * 3.0, at.y * 26.0) + seed * 37.0);
	return mix(colour * mix(0.45, 1.45, streaks), colour * mix(0.15, 1.0, smoothstep(0.16, 0.3, dashes)), pale);
}

float plant_wet() { return rain_now.y > 0.5 ? 1.0 - 0.35 * smoothstep(0.15, 0.45, rain_wetness.x) : 1.0; }

vec3 plant_glow(vec3 colour, vec3 world, vec3 camera) {
	float forward = pow(clamp(dot(normalize(world - camera), sun_dir_world), 0.0, 1.0), 5.0);
	return colour * vec3(0.95, 1.1, 0.5) * sun_glow.rgb * forward * leaf_translucency * 0.32;
}
