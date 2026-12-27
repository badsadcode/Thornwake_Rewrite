// How the sun, the moon and lamps light the world: one light() for the ground, rocks, trees and plants (after Salt & Timber).
// Include last, after defining
//   LIT_WORLD   the varying with the scene position
//   LIT_LEAF    (optional) 0 wood … 1 leaf: light wraps round leaves and glows through them against the sun
//   LIT_UNDER   (optional) metres under water, for the net of light on the bottom
#include "res://Game/Rewrite/Common.gdshaderinc"

void light() {
	float lit_share = ATTENUATION;
	if (LIGHT_IS_DIRECTIONAL) {
		lit_share *= cloud_shadow(LIT_WORLD);
#ifdef LIT_UNDER
		float down = LIT_UNDER, off = distance(LIT_WORLD, viewer);
		if (down > 0.15 && off < 90.0) lit_share *= mix(caustics(LIT_WORLD.xz, down), 1.0, smoothstep(45.0, 90.0, off));
#endif
	}
	float facing = dot(NORMAL, LIGHT);
#ifdef LIT_LEAF
	float leafy = LIT_LEAF;
	float wrap = mix(max(facing, 0.0), max((facing + 0.35) / 1.35, 0.0), leafy);
	float through = pow(max(dot(-LIGHT, VIEW), 0.0), 3.0) * 1.4 + max(-facing, 0.0) * 0.35;
	DIFFUSE_LIGHT += (vec3(wrap) + vec3(1.15, 1.05, 0.45) * through * 0.6 * leafy) * lit_share * LIGHT_COLOR / PI;
	// A flat card seen at a shallow angle would flash white; real leaves scatter that and keep their colour.
	vec3 lit_sheen = mix(vec3(1.0), min(ALBEDO * 2.5, vec3(1.0)) * clamp(facing, 0.0, 1.0), leafy) * 0.6;
#else
	DIFFUSE_LIGHT += max(facing, 0.0) * lit_share * LIGHT_COLOR / PI;
	float lit_sheen = 1.0;
#endif
	SPECULAR_LIGHT += ggx(NORMAL, VIEW, LIGHT, ROUGHNESS) * lit_share * LIGHT_COLOR * SPECULAR_AMOUNT * lit_sheen;
}
