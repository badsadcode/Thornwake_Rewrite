// The sky of Salt & Timber (setting Atmosphere, D310): the colour of the air worked out from sunlight scattering in it, and
// one deck of tall cumulus marched through a cloud map. Written after that game's sky; kept from Thornwake's own (Sky.gdshader):
// stars, moon, planets, aurora, meteors, rainbows, the storm deck, approaching fronts, lightning.
// All light here is already multiplied by the exposure of the hour (SaltAtmosphere.cs, `exposure`), so the game's tone mapping,
// torches, water and rays work with the same amounts of light as under Thornwake's sky.
shader_type sky;
render_mode use_debanding, use_half_res_pass, use_quarter_res_pass;
#define SKY_LIGHT0_COLOR LIGHT0_COLOR
#include "res://Game/Rewrite/SkyCommon.gdshaderinc"

#include "res://Game/Rewrite/SaltClouds.gdshaderinc"

void sky() {
	vec3 dir = EYEDIR;
	float up = dir.y, coverage = cloud_state.z, storm = cloud_state.w;
	vec3 air = whole_air(dir);
	bool clouds_pass = cloud_sky_quarter == 1 ? AT_QUARTER_RES_PASS : AT_HALF_RES_PASS;
	bool idle_pass = cloud_sky_quarter == 1 ? AT_HALF_RES_PASS : AT_QUARTER_RES_PASS;
	if (clouds_pass) {
		vec4 c = AT_CUBEMAP_PASS || up < 0.0 ? vec4(0.0) : // (below the horizon: SaltCloudsNear)
			 march(dir, 1e9, air, cloud_jitter(FRAGCOORD.xy, cloud_more.z), 64, coverage);
		COLOR = c.rgb; ALPHA = c.a;
	} else if (idle_pass) {
		COLOR = vec3(0.0); ALPHA = 0.0;
	} else {
		vec3 sun_dir = LIGHT0_DIRECTION, sun_col = LIGHT0_COLOR * LIGHT0_ENERGY;
		float day = clamp(sun_dir.y * 4.0 + 0.35, 0.08, 1.0);
		vec3 col = air, disc = vec3(0.0);
		vec4 c;
		if (AT_CUBEMAP_PASS) c = march(dir, 1e9, air, 0.5, 14, coverage);
		else {
			c = cloud_sky_quarter == 1 ? QUARTER_RES_COLOR : HALF_RES_COLOR;
			col += night_sky_colour(dir, sun_dir, dark) + (aurora_light(dir, cloud_more.z) + meteor(dir, cloud_more.z) * sky_extra.z) * dark;
			float mu = dot(dir, sun_dir);
			disc = sun_col * (smoothstep(cos(0.0085), cos(0.0068), mu) * 14.0 + pow(max(mu, 0.0), 900.0) * 0.5) * sun_glare * (1.0 - dark) * smoothstep(-0.004, 0.004, up);
			vec4 wall = front_wall(dir, cloud_sky * 0.5, sun_dir, sun_col * 0.5 * (1.0 - dark), col);
			col = col * (1.0 - wall.a) + wall.rgb;
			disc *= 1.0 - wall.a;
		}
		col = (col + disc) * (1.0 - c.a) + c.rgb;
		if (!AT_CUBEMAP_PASS) {
			// Rainbows, as in Sky.gdshader.
			float bow = smoothstep(0.15, 0.5, rain_wetness.x) * (1.0 - smoothstep(0.35, 0.8, storm)) * smoothstep(0.0, 0.05, sun_dir.y)
				* smoothstep(0.67, 0.55, sun_dir.y) * smoothstep(0.0, 0.03, up);
			if (bow > 0.0) { vec4 rb = rainbow(dir, sun_dir, bow * 0.28 * (0.4 + 0.6 * day)); col = col * (1.0 - rb.a) + rb.rgb; }
		}
		// Storms: Thornwake's low grey deck, where it rains.
		float storm_here = storm;
		vec3 overcast;
		if (weather_frame.w > 0.5) {
			vec3 w = wmap(dir.xz * min(700.0 / max(up, 0.02), 60000.0));
			storm_here = max(w.g, w.b * 0.9) * smoothstep(-0.05, 0.02, up) + storm * smoothstep(0.02, -0.05, up);
			storm_here = max(storm_here, storm * smoothstep(0.05, 0.4, up));
			overcast = storm_here > 0.001 ? storm_deck(dir, day, max(storm, storm_here), w.b, sun_dir) : vec3(0.0);
		} else {
			overcast = mix(vec3(0.42, 0.45, 0.48), vec3(0.3, 0.32, 0.35), smoothstep(0.0, 0.5, up)) * (0.35 + 0.65 * day);
			if (storm > 0.01 && up > 0.0 && !AT_CUBEMAP_PASS) {
				vec2 xz = cloud_layers.zw + dir.xz * (700.0 / max(up, 0.03));
				overcast *= mix(1.0, 0.8 + 0.4 * (texture(cloud_tex, xz / 4200.0).r * 0.65 + texture(cloud_tex, xz / 1320.0 + 0.4).g * 0.35), smoothstep(0.02, 0.2, up));
			}
		}
		overcast *= mix(1.0, 0.05 + 0.05 * sky_extra.w, smoothstep(2.0, -10.0, sun_true.w));
		col = mix(col, overcast, storm_here * 0.95);
		if (lightning.z > 0.001) {
			float near_k = 1.0 - smoothstep(1.0, 12.0, lightning.w);
			float side = max(0.0, dot(normalize(dir.xz + vec2(1e-5)), lightning.xy));
			float lobe = mix(pow(side, mix(6.0, 60.0, smoothstep(2.0, 30.0, lightning.w))) * (1.0 - smoothstep(0.02, 0.35, up)), 1.0, near_k * 0.45);
			col += vec3(0.72, 0.78, 1.0) * lightning.z * lobe * clamp(max(storm, c.a) + 0.25, 0.0, 1.0) * (0.3 + 0.55 * near_k) * mix(1.0, 0.12, day);
		}
		COLOR = col;
	}
}
