// A standing tree of the plant library, instanced by PlantField (and drawn alone by the tile batches). See TreePlant.gdshaderinc.
shader_type spatial;
render_mode cull_back, specular_disabled;
#include "res://Game/Rewrite/TreePlant.gdshaderinc"

varying flat vec3 variation;

void vertex() {
	variation = tree_variation(MODEL_MATRIX[0].xyz);
	vec3 root = MODEL_MATRIX[3].xyz;
	mat3 m = mat3(MODEL_MATRIX);
	float scale2 = dot(m[1], m[1]), scale = sqrt(scale2);
	swap = vec2(1.0, 0.0);
	leaf = smoothstep(0.02, 0.15, UV2.y);
	bark_at = VERTEX * scale;
	world_position = root;
	bool gone = scale < 0.0001; // felled: PlantField.Hide
	if (!gone) {
		float dist = distance(root, tree_camera.xyz) / scale;
		if (shown_from > 0.0) {
			gone = dist < shown_from * (1.0 - SWAP);
			swap.x = clamp((dist - shown_from * (1.0 - SWAP)) / (shown_from * SWAP), 0.0, 1.0);
		}
		gone = gone || dist > shown_to;
		swap.y = clamp((dist - shown_to * (1.0 - SWAP)) / (shown_to * SWAP), 0.0, 1.0);
		// Wholly an impostor by now (tree_fade_out below hands over pixel by pixel; the widest crown reaches 17 m).
		if (tree_ranges.w > 0.5 && tree_distance(root) > tree_ranges.x + tree_ranges.z + 20.0) gone = true;
	}
	if (gone) VERTEX = vec3(0.0);
	else {
		vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 offset = plant_wind(root, at, UV2.x, UV2.y, at.y - root.y);
		VERTEX += offset * m / scale2; // (the inverse of a turn and an even scale)
		world_position = at + offset;
	}
}

void fragment() {
	float dither = tree_bayer(FRAGCOORD.xy);
	if (dither >= swap.x || dither < swap.y) discard;
	if (tree_fade_out(world_position, FRAGCOORD.xy, tree_ranges.x)) discard;
	// Branches reach the ground: a camera inside a crown would see only black. Leaves right at it dissolve (not their shadow).
	if (!IN_SHADOW_PASS && leaf > 0.5 && dither >= smoothstep(1.0, 3.2, distance(world_position, tree_camera.xyz))) discard;
	vec4 texel = texture(pixel_map, UV);
	// Small mip levels average the holes in: without this, distant crowns go bald.
	ALPHA = texel.a * (1.0 + max(0.0, textureQueryLod(pixel_map, UV).x) * 0.25);
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	vec3 colour = COLOR.rgb * texel.rgb;
	if (leaf < 0.99) colour = mix(plant_bark(colour, bark_at, 0.0) * plant_wet(), colour, leaf);
	colour *= mix(vec3(1.0), variation, leaf);
	ALBEDO = colour;
	ROUGHNESS = 0.93;
	BACKLIGHT = colour * vec3(0.9, 1.08, 0.55) * leaf_translucency * leaf;
	EMISSION = plant_glow(colour, world_position, CAMERA_POSITION_WORLD) * leaf;
}
