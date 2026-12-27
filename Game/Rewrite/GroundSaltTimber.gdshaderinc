// Salt & Timber's own four layers (Assets/Terrain/SaltTimber: grass,
// forest floor, rock, gravel; colour + height, slope + roughness + cavity), coloured by Thornwake's biomes, so that
// deserts, tundra and swamps keep their character. Used by Terrain.gdshader.
uniform sampler2DArray st_color : filter_linear_mipmap_anisotropic, repeat_enable;   // sRGB, a = height
uniform sampler2DArray st_surface : filter_linear_mipmap_anisotropic, repeat_enable; // slope xy, roughness, cavity
const int ST_GRASS = 0, ST_LITTER = 1, ST_ROCK = 2, ST_GRAVEL = 3;
const vec3 ST_MEAN[4] = { vec3(0.310, 0.400, 0.153), vec3(0.400, 0.310, 0.169), vec3(0.447, 0.431, 0.408), vec3(0.639, 0.592, 0.498) };

struct StLayer { vec3 detail; float height; vec4 surface; }; // detail: colour over the layer's mean; surface: slope xy, roughness, cavity

StLayer st_sample(int layer, vec2 uv) {
	vec4 a = texture(st_color, vec3(uv, float(layer))), n = texture(st_surface, vec3(uv, float(layer)));
	return StLayer(a.rgb / ST_MEAN[layer], a.a, vec4(n.xy * 2.0 - 1.0, n.zw));
}
StLayer st_mix(StLayer a, StLayer b, float t) {
	return StLayer(mix(a.detail, b.detail, t), mix(a.height, b.height, t), mix(a.surface, b.surface, t));
}
// The same texture at two scales, swapped with distance: detail up close, no obvious tiling far away. Both repeat in 1,024 m
// (also turned: 0.8 and 0.6 of 60 tiles are whole), so nothing jumps where p wraps.
StLayer st_ground(int layer, vec2 p, float far) {
	return st_mix(st_sample(layer, p * (394.0 / 1024.0)), st_sample(layer, mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p * (60.0 / 1024.0)), 0.3 + 0.6 * far);
}
// Which of two grounds shows: the higher one stands out where they meet.
float st_over(float weight, float upper, float lower) {
	return clamp((weight * 1.5 - 0.25 + (upper - lower) * 0.7 - 0.1) * 2.2, 0.0, 1.0) * step(0.01, weight);
}
