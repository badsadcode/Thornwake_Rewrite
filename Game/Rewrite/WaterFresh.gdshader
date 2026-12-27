// Rivers, lakes, ponds and the local simulation's water (Water.gdshaderinc). They overlap at their seams, fading into each
// other, so they write no depth.
shader_type spatial;
render_mode world_vertex_coords, cull_disabled, depth_draw_never;
#define FRESH
#include "res://Game/Rewrite/Water.gdshaderinc"
