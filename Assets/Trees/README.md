# Species trees (Tom's Light packs)

27 trees from Tom's JustBadTEXTURES Light packs (`E:\AntiGrav\JustBadTEXTURES\*_Light.zip`: Polish landscapes, taiga and
islands, tree expansion, vegetation pack, world flora), three detail levels each (LOD0/1/2: about 1,700 / 560 / 220
triangles). Drawn instead of the woodland pack when *Tree models* is *species pack* (D303); placement, felling and
everything else stay the slot's own.

`species_map.json`: the game's tree slot (Vegetation.Species) → the file stem here, its pack, species, height, triangle
counts, and `today_scale` (the factor that brings it to the woodland model's height in that slot; 1 where the slot had
only a placeholder). Each GLB is one mesh: a "<species> | wood" surface (bark) and a "<species> | foliage" surface
(alpha-masked, double-sided, vertex colours). Import: no generated LODs (the pack's own levels are used).
