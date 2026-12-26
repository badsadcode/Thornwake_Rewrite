// A piece of a tree being felled (its stump, its falling top) or of its trunk (logs): PlantPieces.cs. Drawn alone, so it
// needs no hand-overs. The axe's notch is painted into the wood; the crown lags behind the trunk as it falls (sag) and
// is pressed flat on the ground instead of standing in it; at the end the crown dissolves into its leaves.
shader_type spatial;
render_mode cull_back, specular_disabled;
#include "res://Game/Rewrite/TreePlant.gdshaderinc"
uniform mat4 place = mat4(1.0);      // the piece in the standing tree (tree space, unscaled)
uniform vec3 cut = vec3(0.0);        // middle of the cut, tree space
uniform vec4 notch = vec4(0.0);      // tree space: direction it opens to (xz), half its width (m), half its height (m)
uniform float back_cut = 0.0;        // 0..1: the thin cut from behind
uniform float crown = 0.0;           // the crown's radius (m, tree space); 0 = nothing bends
uniform vec3 sag = vec3(0.0);        // world metres the outer crown lags behind
uniform vec4 ground = vec4(0.0, 1.0, 0.0, -1000000.0); // plane the crown lies on: normal, height along it
uniform float lying = 0.0;
uniform float dissolve = 0.0;        // 0..1 share of the leaves gone
uniform float bare = 0.0;            // 1: the wood is drawn by the trunk lying there now
uniform float standing = 1.0;        // 1: sways with the wind
varying vec3 stood;
uniform vec3 variation = vec3(1.0);  // of the standing tree (TreeFade.gdshaderinc)

void vertex() {
	mat3 m = mat3(MODEL_MATRIX);
	float scale2 = max(dot(m[1], m[1]), 0.000001), scale = sqrt(scale2);
	leaf = smoothstep(0.02, 0.15, UV2.y);
	stood = (place * vec4(VERTEX, 1.0)).xyz;
	bark_at = stood * scale;
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 offset = plant_wind(MODEL_MATRIX[3].xyz, at, UV2.x, UV2.y, stood.y * scale) * standing;
	if (crown > 0.0) {
		// Not a real soft body: the further out from the trunk, the softer.
		float soft = clamp(smoothstep(0.1, 0.65, length(stood.xz - cut.xz) / crown) + leaf * 0.5, 0.0, 1.0);
		offset += sag * soft;
		// What would end up in the ground is pressed into a low pile on top of it.
		float above = dot(at + offset, ground.xyz) - ground.w, pile = max(crown * scale * 0.16, 0.05);
		float lift = above > pile * 12.0 ? 0.0 : pile * log(1.0 + exp(above / pile)) - above;
		offset += ground.xyz * lift * soft * lying;
	}
	VERTEX += offset * m / scale2;
	world_position = at + offset;
}

void fragment() {
	if (leaf < 0.5 && bare > 0.5) discard;
	if (leaf > 0.5 && ws_hash(floor(UV * 40.0) + floor(bark_at.xz * 6.0)) < dissolve) discard;
	vec4 texel = texture(pixel_map, UV);
	ALPHA = texel.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	vec3 colour = COLOR.rgb * texel.rgb;
	bool sawn = leaf < 0.5 && distance(UV, vec2(0.75, 0.5)) < 0.001; // fresh cuts all share this spot of the texture
	if (leaf < 0.99 && !sawn) colour = mix(plant_bark(colour, bark_at, 0.0) * plant_wet(), colour, leaf);
	colour *= mix(vec3(1.0), variation, leaf);
	if (leaf < 0.5 && !sawn && notch.z > 0.0) {
		// A wedge with a lit floor and a shaded roof; opposite it, later, the back cut.
		vec3 p = stood - cut;
		float side = dot(p.xz, notch.xy), across = (p.x * notch.y - p.z * notch.x) / notch.z;
		float open = notch.w * (1.0 - across * across);
		if (side > 0.0 && abs(p.y) < open) {
			float depth = 1.0 - abs(p.y) / open;
			colour = mix(vec3(0.62, 0.42, 0.22), vec3(0.16, 0.085, 0.04), depth * depth) * (p.y > 0.0 ? 0.55 : 1.0);
		} else if (side < 0.0 && abs(p.y - notch.w * 0.6) < notch.w * 0.16 * step(1.0 - back_cut, 1.0 - abs(across) * 0.9) * step(0.001, back_cut)) colour = vec3(0.2, 0.11, 0.055);
	}
	ALBEDO = colour;
	ROUGHNESS = 0.93;
	BACKLIGHT = colour * vec3(0.9, 1.08, 0.55) * leaf_translucency * leaf;
	EMISSION = plant_glow(colour, world_position, CAMERA_POSITION_WORLD) * leaf;
}
