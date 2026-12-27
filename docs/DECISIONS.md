# Rewrite decisions

Each entry: the decision, why, and what would make us revisit it. Newest at the bottom. Tom can overrule any of
these; questions that genuinely need him are in [QUESTIONS_FOR_TOM.md](QUESTIONS_FOR_TOM.md).

## D1 — Work on `rewrite/main` in Thornwake, not a new repository (2026-10-04)
Tom asked for a new private repo `badsadcode/Thornwake-Rewrite`. The GitHub integration available to the cloud
session refused it: `POST /user/repos: 403 Resource not accessible by integration`. Per Tom's fallback, all work
goes to the branch `rewrite/main` in `badsadcode/Thornwake`. No other branch is touched (including `main` and the
session's default `claude/nifty-feynman-ebsbs1`). Revisit: if Tom creates the empty repo himself, the whole
branch history can be pushed there unchanged.

## D2 — Keep Godot 4.5.1 .NET and C# (2026-10-04)
Same engine family as GangTheGAME, all existing gameplay is C#, Tom's toolchain is pinned to 4.5.1. A rewrite in
another engine would throw away working gameplay and art integration. "Rewrite" here means new world, water and
streaming foundations under the existing game, in line with Master plan §2.1 ("preserve what works").

## D3 — Docs live in the existing lowercase `docs/` folder (2026-10-04)
Tom said `Docs/…`. The repo already has `docs/`; adding `Docs/` would create two folders that collide on
Windows (case-insensitive). On Windows, `Docs\REWRITE_PLAN.md` opens the same file anyway.

## D4 — New engine-independent world core in `Game/WorldGen/` beside the old `Game/Core/` (2026-10-04)
The old core keeps compiling, so the valley game and the old labs keep running at every commit. New code has
its own namespace (`Thornwake.WorldGen`) and its own tests (`Tests/WorldGen`) and benchmarks (`Tests/Benchmarks`).
Old code is archived only after its replacement is proven.

## D5 — Cross-platform deterministic math (2026-10-04)
Measured: the original frozen fingerprints fail on Linux because `Math.Sin/Cos/Exp/Atan2/Pow` differ between C
libraries. The new generator uses only IEEE-exact operations (`+ − × ÷`, `Math.Sqrt`, `Math.Floor`) plus our own
polynomial `DetMath` functions. .NET's JIT does not fuse multiply-adds on its own, so results are bit-identical
across x64/ARM64 Windows/Linux. Needed for multiplayer (design bible §48, §60) and for tests that pass in CI.
Revisit only if profiling shows DetMath is a bottleneck (it is not on the hot path; noise uses only + − ×).

## D6 — Reproduce A4 macro layout instead of inventing a new one (2026-10-04)
Tom has looked at and accepted A4's continents/islands/mountain belts. The new `WorldLayout` ports the A4
placement logic (same seeds, same RNG streams), so a given profile + seed yields recognisably the same
continents and ranges. The new generator adds what A4 lacks (erosion, rivers, lakes, walking-scale detail)
and is a **new generator version**: it does not claim to match A4 heights bit-for-bit, and old A4 manifests
remain readable by the old code.

## D7 — Rasterize global structure once per world (2026-10-04)
A4 recomputes continent and mountain-belt geometry at every sample (1.4–2.2 µs). The new plan rasterizes
smooth global fields (land influence, mountain envelope, eroded base relief) into 1024×1024 float grids over
the whole world (0.5–2 km cells, ~4 MB per channel), built in parallel once. Point queries are a bicubic lookup
plus noise octaves. Fine detail that a 0.5–2 km raster cannot hold (coast wiggles, ridged rock relief, hills)
stays procedural per sample, so there is no resolution cap at walking scale. Raster-scale erosion and hydrology
(M2) become simple grid algorithms instead of bounded certified searches.

## D8 — Replace the hydrology research chain with standard grid algorithms (2026-10-04)
Priority-flood depression filling (Barnes 2014), D8 flow and accumulation, implicit stream-power erosion
(Braun & Willett 2013) on the macro raster, then river polylines and lakes as vector features carved into the
sampler. These are linear or n·log n on the raster, well understood, and produce the visible rivers, lakes and
valleys the Master plan asks for. The old chain's useful policies (ocean outlets only, lakes have spill levels
and outlets, macro is a skeleton refined locally, finite lakes with rate-limited river inflow) are kept as rules.

## D9 — Rasterize A4's hills and broad mountain relief; drop its finest mountain octave (2026-10-04)
Measured: evaluating A4's hill noise, mountain warp and 3-octave ridged relief per sample made even the
macro-only sample cost 0.4 µs. All of it except the finest octave (≈ 0.16 mountain widths, 0.7–2.4 km) is smooth
at raster scale, so it now lives in the `Relief` and `Mountain` channels. The finest octave is replaced by the
new walking-scale ridged rock detail, which also removes A4's long value-noise crease arcs. Result: macro sample
0.13 µs, and heights still track A4 (median Δ 0.3 m).

## D10 — Noise amplitudes mean "typical height" (2026-10-04)
Raw Perlin-style gradient noise has a standard deviation of only ~0.18, and normalising fBm by the sum of
amplitudes shrinks it again, so the first detail pass was ~10× flatter than its parameters said. Gradient noise
is now scaled to ~0.4 std and fractal sums use RMS normalisation; skipped LOD octaves never renormalise, so
distant tiles equal near tiles minus small bumps.

## D11 — Detail is LOD-aware through a minimum wavelength (2026-10-04)
Every sampler call takes `minWavelength` (≈ 2 × vertex spacing). Octaves below it are skipped, the last one fades,
so far terrain costs fewer octaves and does not alias. Collision and gameplay use 2 m. Tests check that a 64 m LOD
stays within ~2 m mean of the 2 m terrain.

## D12 — Ship a playable preview before the renderer milestone is "finished" (2026-10-04)
Tom asked for an EXE to play. The preview builds on the finished M1/M2 core with first versions of M4 (streaming
LOD), M5 (water) and M7 (trees). Nested-ring LOD with skirts was chosen over a GPU clipmap because collision,
water and trees all come from the same CPU tile data and it is verifiable in the cloud.

## D13 — A launcher becomes the main scene (2026-10-04)
Both the new world and the original valley game must be reachable from one EXE. `Game/Launcher.tscn` offers both;
existing command-line tooling keeps working (`--smoke-test` forwards to the valley game). The `TEST_*.cmd`
scripts open their scenes directly and are unaffected; `TEST_REWRITE_WORLD.cmd` opens the new world.

## D14 — River surfaces from the detailed terrain along the final course (2026-10-04)
Tom's "canyon" screenshot: surfaces came from coarse 750 m raster cells while the terrain the player sees is the
bicubic raster plus detail; meandering courses climbed valley sides and the capped floodplain cut trenches. Surfaces
are now recomputed from the bicubic height along the smoothed, meandering course (network order, same junction/lake
rules), valley sides are slope-limited, and the terrain combines all nearby river segments continuously (per reach:
true nearest distance + softly averaged level/width/depth). Cost: point samples near rivers ~2× slower; tile building
almost unchanged; Vast world keeps ~200 MB of river data (optimisation noted for later).

## D15 — FXAA instead of MSAA in the new world (2026-10-04)
The water shader reads the screen and depth textures. With MSAA it produced lines along water triangle edges (Tom's
screenshots) and, in the cloud renderer, lost refraction entirely. The new world scene disables MSAA and uses FXAA.
The original valley game keeps the project's MSAA setting.

## D16 — Distant trees as shader-drawn cards (2026-10-04)
The woodland pack's lowest LOD is still 200–700 triangles. Beyond ~400 m trees are camera-facing quads with a
pixel-stepped silhouette in the species' crown colour (FarTree.gdshader), placed by the same forest rules with
coarser cells at greater distance; beyond ~6 km the terrain's forest tint carries the look.

## D17 — River courses: smoothed grid path + sine meanders (2026-10-04)
The D8 cell path (750–1000 m cells) is resampled every quarter cell and Gaussian smoothed (σ ≈ 0.8 cell, ends
fixed), then displaced perpendicular to it by three scales: a sine meander whose wavelength drifts ±40 % around
12 widths with amplitude ≤ 0.16 wavelengths (bend radius ≥ ~2 widths, as in real rivers); valley bends (2-octave
noise, ~700 m); km-scale wander. Points every ~0.9 widths (12–110 m). Delta branches use the same shaping.
Sea mouths continue 900 m straight out so they always meet the detailed coastline. All three scales and the width
variation are `TerrainStyle` parameters (New world tab).

## D18 — LOD-aware channel edge (2026-10-04)
On tiles coarser than level 0 the sampler replaces the channel's cross-section within ±1.5 vertex spacings of
the waterline by a straight ramp in distance (same slope inside and out). Linear interpolation of such a function
reproduces the waterline exactly, so distant river edges are smooth instead of saw-toothed. Channels narrower than
one spacing are drawn one spacing wide (continuous rather than dotted far away). Level 0 (collision) is unchanged.

## D19 — Settings as data (2026-10-04)
`GameSettings` holds every player setting as a `Setting` (key, section, range/options, default, tooltip,
"rebuild tiles" flag); the menu is generated from the list and values persist in `user://rewrite_settings.cfg`.
Tile builds capture a `DetailConfig` snapshot when scheduled (worker threads never read live settings); a detail or
distance change rebuilds tiles in place (old tiles stay until replaced). World-generation parameters are a separate
list (`WorldGenOptions`) applied to the preset profile and `TerrainStyle` at generation; the same preset, seed and
parameters always give the same world.

## D20 — Clouds via a global shader uniform; shadows via a decal (2026-10-04)
Sky clouds sample a tileable noise texture on a plane 1.6 km up. Cloud position and coverage are a *global* shader
uniform, so per-frame updates do not dirty the sky material (which would re-bake the radiance map every frame).
Cloud shadows: one large decal (3×3 copies of the same tile, so it can jump by a tile invisibly) offset along the sun
direction, which darkens everything opaque (terrain, trees, rocks, the player) under its cloud. Sun shafts: a
screen-space radial pass over unoccluded sky pixels (cheap; works with clouds, ridges and canopies).

## D21 — River current from the water surface gradient (2026-10-04)
Each water vertex gets a current vector: downhill along the water level's gradient on the tile grid, speed
√slope × 6 m/s (0.3–3.5), smoothed and extended to bank vertices. The shader advects ripples in two cross-faded
phases (a standard flow map) and smears them along the flow with a second tap; no rotated coordinates, because at
world positions of hundreds of km rotating them scrambles the pattern.

## D22 — Local water simulation: a moving 128 m window over the generated world (2026-10-05)
GangTheGAME's WaterField ("virtual pipes" shallow water, exact mass conservation) is ported engine-free as
`Game/Simulation/LocalWater.cs` and adapted to world scale: 0.5 m cells (0.25 m in GangTheGAME: 4× cheaper, and the
world's mesh is 2 m), a window of 8×8 chunks of 16 m that follows the player in whole chunks, a dormant store for wet
chunks that leave the window (resumed when they return), and only the wet bounding box stepped (~1.4 ms per step
with rain over the whole window). Ground is interpolated exactly like the rendered level-0 mesh. Generated rivers,
lakes and the sea are *sinks*: simulated water that reaches them joins them. The generated water bodies themselves
are not simulated (their levels come from hydrology, which is not a hydraulic equilibrium; simulating them would
make them drift away from the rendered rivers). Simulating rivers locally (e.g. damming) is a later step once
terrain editing (M8) exists.

## D23 — Terrain edits as a sparse 1 m offset layer read by the sampler (2026-10-05)
`TerrainEdits` stores player changes as height offsets on a 1 m vertex grid in 32 m chunks (bilinear), consulted at
the end of `TerrainSampler.Sample`, so every consumer (tile meshes, collision, scatter, the water simulation's
ground) sees the same edited ground with no special cases; an unedited world pays one empty-dictionary check and is
bit-identical to the generator (fingerprints unchanged). Chunks are copy-on-write, so tile builders on worker
threads never see a half-applied edit. An edit rebuilds the tiles it touches at levels 0–2 (old tiles stay until
replaced) and reloads the water simulation's ground there. Ground raised out of a river or lake is dry; lowered
ground does not fill by itself (the local water simulation does that). Not yet: saving edits, material layers
(soil/rock), tools and costs (M9 gameplay).

## D24 — Slope-aligned gully noise: tried and rejected (2026-10-05)
Tried "erosion noise" gullies (cosines across the local slope direction around jittered lattice points, two
octaves, 90 m and 32 m) in the sampler. With the slope direction taken from the eroded macro raster plus the broad
rolling hills, it is nearly constant over hundreds of metres, so the grooves came out as long straight parallel
scratches; at a strength where they did not, they were invisible next to the ridged mountain detail. Reverted.
A convincing version needs the slope of the finer terrain itself (iterating octaves on their own gradients), which
costs several extra noise evaluations per sample; revisit with M3 materials if hillsides still look too smooth.

## D25 — Build 5 generation kept reproducible (2026-10-05)
Tom asked to keep the build-5 generation as a fallback before changing it. Build 5 is commit `cdb2e31` on
`rewrite/main`; in addition every generation change since is a `TerrainStyle` parameter whose zero value restores
the build-5 behaviour (bank variation, shore slope), exposed as **New world → "Build 5 terrain (for comparison)"**. A
test (`Build 5 terrain still reproducible`) checks the build-5 terrain fingerprints bit for bit
(`Tests/WorldGen/Fixtures/terrain-build5.json`). Future generation changes follow the same rule.

## D26 — Natural river banks without touching the course (2026-10-05)
The centreline stays smooth. Each bank's waterline moves by its own offset along the reach (distance along the
reach and side of the river are now part of every river hit): a slow ±30 % widening/narrowing, a wobble of a few
metres with a finer ripple, and bulges (shallow shelves, wading depth) or cuts every ~100 m. The offset moves the
channel edge and bank only and fades across the bank, so the valley floor keeps its smooth shape. Noise scales come
from one width per reach (the local width drifts slightly; at tens of km along a reach that jumped the noise).
Terrain shader: bank strip in patches of mud, pale sand/gravel and damp grass.

## D27 — Rivers, lakes and the sea feed the local water simulation (2026-10-05)
Generated water cells were pure sinks, so ground dug next to a river stayed dry (Tom). They are now fixed-level
reservoirs: water flows out of them into lower non-water neighbours and is counted as drawn; runoff into them is
absorbed as before. Only water cells next to lower dry ground ("feeders", usually none until the player digs) are
stepped, so an untouched world costs nothing extra.

## D28 — Steeper shores (2026-10-05)
With the macro ramp alone, the sea stayed ankle-deep for hundreds of metres and beaches were wide flats (Tom: shallow
part too large, waves stretched). The sampler estimates the distance to the detailed coastline (land influence over
its gradient) and applies a beach profile: the sea floor deepens at ~3.5 % toward ~25 m, the land rises at ~2.5 %
toward ~3.5 m; beyond, the macro shape. Parameter `ShoreSlope` (New world → Shore steepness; 0 = build 5).

## D29 — Trees, rocks and logs are world objects, not graphics options (2026-10-05)
Tom: trees (and logs, rocks, other objects) will matter for gameplay, so what exists must not depend on a graphics
setting. Forest cover and density, rocks and props moved from Settings to the world's parameters (`TerrainStyle`,
New world → Forests and objects), fixed at generation. Settings keep only draw distances (detailed trees, tree cards,
small objects) and decorative grass. Every object already has a stable identity: its kind plus the world-aligned cell
it was placed on (deterministic from seed and parameters). Harvesting, felling or planting (M9) will store changes
per chunk against those identities, the same way terrain edits overlay the generated ground.

## D30 — Terrain tools (2026-10-05)
`TerrainSculpt` (engine-free, tested) applies one tool use to the edit layer: modes dig/raise/flatten/smooth, shapes
round (soft), round (hard), square and directional (a capsule along the aiming ray: dig into a slope, build out
from it). Each use is limited by the tool's strength, by ground hardness (mountains and steep ground are rock: soft
tools reach ~10 %, the pickaxe ~90 %) and by a volume budget (the soil bag, 1.5 m³: digging fills it, filling
empties it). `Toolbox` holds the tools (1 hands, 2 shovel, 3 pickaxe, 4 hoe, 5 terraform dev tool with adjustable
mode, shape, radius and strength, no limits), reach checks and a projected preview ring coloured by mode (red out of
reach). Objects (trees, grass, rocks) are on render layer 2 so previews project onto the ground only.
Limits now: 1 m edit grid (small tools touch few vertices), edits not saved yet.

## D31 — Caves need a volumetric layer (planned, M10) (2026-10-05)
Tom needs player-dug caves and generated natural cave systems. The surface stays a height field (fast, LOD to the
horizon); caves will be a separate volumetric layer only where needed: a signed-distance field in sparse chunks
(e.g. 0.5 m voxels in 16 m chunks) combining generated cave networks (worm/tunnel splines and chambers placed
deterministically per region, more in karst/mountain areas) and player carving, meshed with dual contouring /
marching cubes near the player, with openings cut into the height field where a cave meets the surface. The same
`TerrainSculpt` tool interface will carve it (the directional dig becomes a true tunnel there).

## D32 — River mouths blend into sea and lake beds (2026-10-05)
Tom: a hard step where rivers enter the sea or a lake. Two causes: raised banks (levees) continued along estuaries,
standing as dykes between river and sea; and the channel bed ended abruptly against a shallower sea/lake floor.
Now (style `MouthBlend`, New world → Terrain version "Preview 7" restores the old shape): levees fade out over the
river's last stretch; the channel continues as a groove into the sea floor (fading over the ~880 m continuation) or
the lake bed; samples near a mouth carry a `Plume` value so the water shader tints the sea/lake with the river's
greener, siltier water.

## D33 — Ocean waves shared by shader and gameplay (2026-10-05)
Boats are planned (Valheim / Sea of Thieves level), so waves must be queryable. `OceanWaves` (engine-free) defines
6 Gerstner waves from a sea state 0..1 (calm ripples of a few cm … storm swell of ~80 m wavelength and ~5 m crests)
and the wind direction; the water shader evaluates the same waves from the same uniforms and the same clock (global
`ocean_time`). `Height(x, z, t)` inverts the horizontal Gerstner motion (tested to < 1 mm). Waves shrink in water
shallower than ~12 % of their wavelength; lakes carry only the short waves; coarse distant tiles drop waves shorter
than a few vertex spacings. Sea state: Settings → Sky, plus up to +0.45 while it rains. Swimming follows the waves.
Shore: the sea's water mesh reaches ~14 m under the beach and rises and falls every ~9 s (swash), with foam at the
moving waterline and breaker bands rolling in over the shallows; whitecaps on crests in rough seas.
Next for boats: a buoyancy helper sampling `Height` at hull points; wave-aware sea floor (deeper water offshore
already from D28); later spectral waves (FFT) if Gerstner sums look too regular at sea.

## D34 — Digging by a river: one water surface (2026-10-05)
The river's tile water sheet was stretched over dug ground next to it while the local simulation drew the dug water
at its own level: overlapping sheets with gaps. Dug vertices are now left to the simulation, and the simulation also
draws river/lake cells next to its water at their surface, so the two meet.

## D35 — World types are size-independent recipes (2026-10-05)
Tom: pick world size, world type, seed and optional parameters (Auto by default), see a 2D map, then generate —
inspired by Azgaar's Fantasy Map Generator, no Azgaar code. A `WorldRecipe` anchors each type on a tuned preset at
its native size and returns exactly that preset there with every choice on Auto (existing worlds unchanged; tested
by digest). At other sizes counts follow coverage (continents and islands ∝ size^0.8, radii adjusted so the land
share stays in range — tested at 128 km / native / 4096 km); mainland types keep one landmass; mountains narrow on
small worlds. Overrides (continents, islands, ranges, size/roughness/height/width multipliers) win over Auto.
Compromise: the presets' land share (13–19 %) is lower than Tom's suggested targets; raising it would change every
existing world, so *Continent size ×* is the knob for now. Details: WORLD_CREATION.md.

## D36 — World types as data; player-made types (2026-10-05)
A world type is a JSON definition (id, name, description, mainland flag, full `WorldProfile`, starting parameter
values). The creation screen saves the current setup as a new type in `user://world_types/`, loaded at startup and
listed after the built-in types; files are hand-editable for deeper tweaks and validated on load (broken files are
skipped). Landform templates (the idea of Azgaar's heightmap templates, own code): an optional `Landforms` step list
in the profile (Hills, Raise, Lower, Basin, Range, Trough, Strait, Islands, Mask), all positions and sizes as world
fractions with seed-picked ranges, compiled per world into blobs and smoothly bending lines (domain-warped, coast
noise, group-max at line joints, cuts never deepen open sea) and added to the macro land/relief/mountain channels
before erosion and rivers. `Landforms` is omitted from the profile JSON when null, so every existing digest and world
is unchanged; the profile may then have 0 continents. Five built-in template types (inland sea, shattered lands,
rift continent, twin continents, great peninsula). Next: a world type editor with a live map.

## D37 — Rain water persists; cosmetic puddles (2026-10-05)
Tom: rain water vanished the moment rain stopped, but unlimited rain must not flood the world. The simulation now
has soil with limited capacity: infiltration falls as the soil saturates (∝ (1 − saturation)²) down to a small
floor, saturated soil drains slowly, and standing water evaporates slowly. A dug pond fills during rain and stays
for a long time; puddles on open ground soak away over minutes (tested: 2.3 of 3 m³ left after 10 min). Wetness
edges are blurred and noise-thresholded instead of 0.5 m squares. Separately, a cosmetic `rain_wetness` global
darkens and glosses all terrain and draws non-simulated puddles in hollows, fading after the rain. Reservoirs (river
and lake water) feed only edited cells, so they never leak into untouched banks.

## D38 — Natural world types: heightmap templates (2026-10-05)
Tom: land shapes too round; Vast continents best; Azgaar's more interesting — new versions, existing unchanged,
adapted from how Azgaar does it. Read his heightmap generator (MIT, open source) for the method; wrote Thornwake's
own: 160×160 hex grid, heights 0–100 (sea 20), steps Hill/Pit (breadth-first spread, child = parent^0.985 ×
U(0.9,1.1) − 0.35: the subtraction gives a finite reach so many hills' tails do not add up to land everywhere),
Range/Trough (greedy wandering paths, sideways spread h^0.86 − 1, downhill spurs), Strait, Mask, Add, Multiply,
Smooth, Invert, fractional counts; a final smoothing pass (single-cell roughness read as mossy coasts). Sampled
bilinearly with a domain warp and a light fractal at sub-grid scales into the macro land/relief/mountain channels
(land = (h − 20)/22 above the sea, (h − 20)/16 below; uplands from h; mountains from h > 55 × ruggedness). Own
templates for all world types (11 natural types), tuned by maps at 512 km over several seeds. `Profile.Heightmap`
is omitted from the digest JSON when null, so every existing world is unchanged.

## D39 — Estuaries and walkable banks (terrain revision 9) (2026-10-05)
Tom: a step where rivers meet the sea/lakes; water walls by dug/spring cells. Found by a 1 m step probe at mouths:
bulging banks squeezed the bank into cliffs (up to ~4× steeper), and per-segment along jumps drew streaks and ribs.
Revision 9 (`TerrainStyle.Revision`; Terrain version "Build 8" keeps 8, bit-exact test): estuary over the last
8 widths + 200 m before the coastline/lake (channel ×1.7 wider, bank ×3 wider and 60 % lower, footprint unchanged
so spatial-index hits stay complete); bulges as shallow ledges, only slow widening and cuts shift the bank (fade
grows with the shift); beach shift fades behind the bank; along blended between equally near segments with a
tight cutoff (a wide one pulled in far meander loops at spatial-grid borders: square terraces); sea groove matches
the estuary. Water: tile sheets skip squares at dug ground below the water; the simulation draws dug river cells
and keeps undrawn river cells at the surface (no curtains); river cell levels are corner averages.

## D40 — Small worlds keep real-size landforms (2026-10-05)
Tom: small worlds look smooth and blobby, big ones detailed. Recipes scaled mountain width with (radius ratio)^0.7,
height down to 35 %, broad hills with size^0.6: at 32 km, 2 km-wide cones and 1.5 km round hill bumps. Scale
revision 9 (`WorldChoices.ScaleRevision`; Terrain version "Build 8" keeps 8): width ^0.35, height ≥ 70 %, hill
wavelength ^0.3 (≥ min(4 km, 10 % of the world)), hill height ≥ 70 %. A small world is a region of a big one, not a
shrunken copy. (Erosion already works in grid cells, so it was not the cause.)

## D41 — Seas: 12 waves, swell, crest foam and glow (2026-10-05)
Tom: waves too artificial; Sea of Thieves as the reference (shape, shader, storm foam). Gerstner kept (gameplay
must query the same surface): 10 wind-sea waves (ratio 0.72, spread around the wind, more aligned in storms) + 2
swells from other directions (tiny when calm, ~2.4 m in storms); per-wave choppiness q = chop/(k·A·N) so crests
sharpen without folding (chop 0.45 → 0.95). Shader: whitecaps from the Gerstner Jacobian (surface compression at
crests) in a cellular foam pattern; turquoise light through thin crests when looking toward the sun; mid-scale
chop normals growing with the sea state. Storm crests ~8 m; CPU height query 10 fixed-point iterations (< 2 mm).
Next for SoT-level seas if needed: FFT spectrum on the GPU with a CPU readback for buoyancy, foam persistence buffer.

## D42 — Climate and data-driven biomes, phase 1 (2026-10-05)
Tom asked for many biomes; Noor's spec (`docs/design-inbox/NOOR_BIOME_SPEC.md`) set the architecture; plan in
`docs/BIOMES_PLAN.md`, my earlier idea in `docs/BIOMES_V0.md`. Climate: temperature = 28 − 0.0078·lat² − 6.5 °C/km
+ offset, latitude span grows with world size (6° … 70°); moisture carried inland by latitude-band winds with
orographic rain and rain shadows. Biomes are data (`Content/biomes.json`, `Content/asset_sets.json`, plus
`user://biomes/*.json`, `user://asset_sets/*.json`; same id replaces a built-in). Placement = weight × soft range
memberships × coast/river affinity × region noise at the biome's own scale; patch biomes (Ancient forest, Blighted
swamp, Volcanic) as seeded patches inside hosts; neighbour rules; the best three per cell blend (squared weights,
warped bilinear sampling → organic borders). The world generator still owns geography; biomes don't change the
terrain yet (phases 3–4). Terrain version "Build 9" and older turn biomes off (one classic biome = the build 9
look, terrain bit-exact). F4 tints biomes in game; the HUD names the biome; "Show biomes" on the world preview.

## D43 — Placeholder plants, leaf translucency, layered and volumetric clouds, biome skies (2026-10-05)
Tom (round 6): placeholder art for missing plants in pixel style (Valheim and the existing pack as reference);
optional biome skies; cloud layers at different speeds as a setting, volumetric clouds to test later; subsurface
scattering on canopies and plants, configurable.
* Plants: no Blender in the cloud, so 10 species (2 palms, saguaro, barrel cacti, dead tree, snag, acacia, jungle
  giant with buttresses and vines, swamp cypress with hanging moss, dry shrub) are built in code
  (`PlaceholderPlants.cs`): low-poly tubes, lumpy crowns, folded fronds, cut-out cards; textures are generated
  64 px pixel maps with 5-tone palettes and ordered dithering (`Tests/WorldGen --plant-textures`, PNGs in
  `Assets/Vegetation/Placeholder`, replaceable). Fixed seeds per species; biomes reference them through asset sets
  only, so real GLBs can replace them later without touching biome data. A test checks every tree-set name exists.
* Translucency: Godot's BACKLIGHT (light transmitted to the far side of thin geometry) on the woodland canopy, the
  placeholder foliage, grass and far tree cards, from one global `leaf_translucency` (setting 0–2, default 0.8).
  The valley game shares Canopy.gdshader but never sets the global, so it stays 0 there (unchanged).
* Clouds: setting Cloud quality — one layer (build 10), layered (default: cirrus at 7 km, slow, veered heading;
  main deck at 1.6 km; ragged low clouds at 0.9 km, 1.9× faster), volumetric (experimental: the main deck
  ray-marched as a 1.3–2.9 km slab, 40 steps + 4 light steps, Henyey-Greenstein silver lining, powder term,
  quarter-resolution pass). Drift wraps where each layer's texture repeats exactly (integer texture scales after a
  3-4-5 rotation), so no jumps; the main layer's detail scale 3.7 → 4 for the same reason.
* Ground fog (Tom: ground-level fog, mist in some areas): Godot height fog fogs any surface below a height by its
  depth below it alone, so the height is kept ~2 m under the player's ground (following slowly): valleys, rivers and
  lakes below fill with mist. Amount: dawn/dusk, misty biomes (Atmosphere.Mist, Fog), wet ground after rain, rain,
  water nearby; burns off toward noon. Mist wisps (both modes): soft billboard sheets on a world-anchored 16 m grid
  around the player, hugging ground or water, denser in hollows, depth-faded where they meet the ground — they work on
  any GPU. "+ mist patches" adds a volumetric fog box (fog shader, world-anchored noise); volumetric fog does not draw
  in the cloud's software renderer, so that part is untested here. Depth of field: far blur only (option).
* Cliffs (Tom liked the sharp sea cliffs, wanted them less stretched and dressed): the terrain shader blends two side
  projections on steep faces (strata, ledge seams, cracks); level-0 tiles find lips (a ≥ 1.8 m drop within 3 m next to
  flat ground) for hanging-grass and root cards (pixel textures) and cliff feet for scree boulders.
* Biome skies (option, default off = realistic): biomes set `Atmosphere.SkyTint` and `Haze`; the blend around the
  player tints the sky, adds horizon haze and fog, easing over ~3 s; "subtle" applies half.

## D44 — Round 7: time, sky, weather, wind, cliffs, collision, map, biome layouts (2026-10-05)
* Fixes: trees in cells straddling a tile's far edge were dropped (tree-free lanes along every tile border); cliff
  dressing only where a real cliff starts (face ≥ 60°, ≥ 1.2 steeper than the top, ≥ 3.5 m drop), irregular; mist
  wisps fade when seen from above; god rays only from very bright sky so clouds cut them; Sun setting classic (build
  11) / natural (colour, size and glow follow the sun's height), Sun glare multiplier.
* Collision for trunks (per species radius), dead trees, cacti, stumps, logs, bushes, rocks and boulders on level-0
  tiles (static shapes on the tile body).
* World map (M): terrain/biome view, wheel zoom at the cursor, drag, right-click teleports onto the ground.
* GameClock: day length setting (default 120 real minutes per game day, up to real time); daylight share realistic
  from latitude (the player's) and season, or a custom %; day and night run at different speeds to fit the real
  minutes. Sun and moon positions from spherical astronomy (declination from the season, 29.5-day moon); stars on
  a cube-face grid, Milky Way band, planets on the ecliptic, moon with phase and moonlight; fog dims at night.
* Wind: direction veers over game hours, speed gusts over seconds and rises in storms; drives clouds (high layer
  veered), waves (heading follows), mist, grass, plants and woodland canopy sway (global `wind`; 0 in the valley game).
* Weather: fronts over game hours (two noise scales), rain when a front exceeds a threshold set by the local annual
  rainfall (deserts rarely, rainforests often), heavier above it; storms → lightning flashes; snow when below ~1 °C or
  on snowy ground; settles over real seconds to minutes; Weather on/off and Rain frequency settings; H forces rain.
* Water tint per biome (Water.WaterTint/WaterTintStrength), carried on the water sheet's UV2.
* Cliffs: tileable 128 px pixel rock texture (irregular faulted strata, pinch-outs, fractures), projected from three
  sides on all bare rock, strata wandering along faces; blocky flat-faced rock slabs set into cliff faces (nearest
  tiles), huge boulders, rocky shore patches (rocks + bare rock instead of sand); rocks use the texture tinted with
  the biome rock colour (MultiMesh colours).
* Swamps: permanent murky pools in flat wet ground (terrain shader noise) with mud rims; reeds placed along the same
  pool edges (C# replica of the shader's hash), no grass in pools.
* Biome layout: realistic (default, unchanged) or patchwork (jittered regions at a patch size, random biomes by
  weight, rare ones stay rare, upland biomes on mountains, warped and blended borders); per-biome toggles. New
  ClimateSettings fields are omitted from JSON at their defaults (saved worlds and types unchanged).
* Cloud resolution setting (256/512/1024 with finer octaves). Volumetric clouds now render (half-res pass).

## D45 — Round 8: real wetland water, four swamp types, light beams under clouds (2026-10-05)
* Terrain revision 11 (the default; "Build 9" and older unchanged): wetland biomes carve **real standing water**.
  New `Water.Pools` (share of flat ground under water), `PoolDepth`, `PoolSize`, `PoolChannels` (0 round pools … 1
  long winding channels). A world noise mask (round pools, or lines where a domain-warped noise crosses zero) above a
  threshold from the coverage (quantile tables built at start, so the share is right for any noise) marks the
  water; the ground around follows a profile about a flat level — 0.25 m bank, bed down to the depth over a few metres,
  a little of the local relief — then blends back. The level is the ground without its relief shorter than 500 m.
  Water only where the shaped ground is below the level next to the mask: never dry ground under a pool surface.
  New water kind **Pond** (no body id, calm, lake-like shading without waves, murky underwater view).
* `Terrain.Flatten` now works in wetland biomes (walking-scale relief × (1 − flatten)), so pool surfaces stay level.
  Where there are pools the ground flattens further (to ~8 % of its relief) so pool surfaces stay level. Pools fade
  near rivers, lake shores, the coast, mountains and slopes > ~3 %. Build 12 terrain (revision 10) is kept
  bit-exact (new fixture terrain-build12.json); terrain-r1 re-recorded.
* Swamp types (Tom's references): **Swamp** (wooded, existing), **Marsh** (open grey bog, Dead Marshes: many pools,
  pale tussocks, reeds, dead snags, mist), **Fen** (northern: winding channels through green sedge and bog shrubs,
  lily pads, scattered spruce/tamarack), **Bayou** (Louisiana: broad brown water, bald cypress with Spanish moss
  standing in it, water hyacinth mats). Blighted swamp gets pools too. Mixed areas blend as before.
* Vegetation: `WaterTrees` (trees standing in pools up to ~1.2 m deep), `FloatingPlants`, `Shrubs` + `ShrubKind`
  (bog / tussock); `AquaticPlants` "Hyacinth" or lily pads. Placeholder art: bald cypress A/B (fluted base, flat
  feathery crown, long Spanish moss), bog shrub, tussock, sedge, lily pads, hyacinth mat (pixel textures).
* Pool beds: dark peat and silt with sunken leaves and twigs; wetland pool margins dark mud and moss. The old
  shader-only painted pools are gone (reeds line the real pools).
* **Light beams under clouds** (crepuscular rays; setting, default 1): a full-screen pass marches each view ray
  through the air below the cloud deck; the cloud above each point toward the light (same texture, plane, drift and
  offset as the cloud shadows) says if that air is lit; forward-scattering phase; only with broken cloud. Follows the
  moon at night (fainter, silver-blue, with its phase). Works with the sun hidden or off screen.

## D46 — Round 9: biome landforms — dunes, mesas, needle spires (2026-10-06)
* Terrain revision 12 (the default): `Terrain.Features` works for `"dunes"`, `"mesas"` and `"spires"` (strength 0 … 1,
  spires up to 1.5), applied on top of the walking-scale detail before rivers carve (rivers cut gaps and canyons).
  * Dunes: transverse ridges across one sand-moving wind heading per world (a varying heading rotated far-from-origin
    coordinates into 5 m ripples), long windward slope, ~35° slip face, 4–12 m high, ~90 m apart, crests curving and
    breaking up; dune fields and calmer sheets; other relief smoothed; fade out on tiles too coarse to carry them.
  * Mesas: flat-topped uplands 40–110 m (noise above a threshold), stepped into 12–21 m cliff-sided tiers. Only the
    uplift is terraced (terracing the regional slope gave contour benches). Outline noise keeps all octaves at every
    detail level, so far mesas do not shift.
  * Spires: needle rocks 12–55 m tall and ≥ 4.2× their radius, near-vertical walls, small scree flare, jittered 36 m
    grid; on coarse tiles wider (stay visible from afar); height fades across the edge of spire biomes.
  * Lake shores keep their basins (landforms fade within the 2-cell lake search).
* Revision 12 blends biome terrain over every contributing biome (continuous); the two-strongest blend stepped where
  the second place switched (invisible in colours, a step in landforms). Revision 11 keeps the old blend.
* Pools (revision 12): shaping fades in with coverage (no step where coverage crosses the cut-off), edge blends
  stretch with the height they cover, dry shore stands 4 cm clear of the water, lake fade ends inside the lake search.
* New patch biome Needle Rocks (Thousand Needles style) inside badlands, desert and savanna; badlands get mesas and a
  few spires; desert dunes.
* Tests: landforms (dunes, mesas, spires where their biomes are, none elsewhere); Build 13 terrain (revision 11) with
  the build 13 biome catalogue; walkability and LOD tests leave out deliberate cliffs, spires and dunes.
* Later: volcanoes (two-pass, before hydrology), canyons as deeper river incision in dry rock, ravines, boulder fields.

## D47 — Water experiment: an opt-in alternative water (2026-10-06)
* Tom asked for a richer, smooth, non-faceted water experiment for oceans, lakes and rivers, keeping biome tint and the
  terrain-aware behaviour, without losing the current water. Classic water stays the default and untouched (backup
  point 3511e4b); `WaterExperimental.gdshader` is selected by the setting fx.water_style. One material, shader swapped
  in place, so all uniforms carry over and existing tiles switch instantly.
* Per-pixel analytic wave normals (full Gerstner sum at the undisplaced position) instead of per-vertex normals: far,
  coarse water shades smoothly. Geometry keeps the waves the mesh can carry (≥ 5 vertex spacings).
* Shore waves: phase = shallow-water travel time to the point, φ = 2ω√d/(s√g) (d depth, s bed slope), so crests follow
  depth contours and travel shoreward with the right local wavelength (T√(gd)); Green's-law shoaling capped at
  breaking (H ≤ 0.75 d); breaking drives foam on and behind the crest. Bed gradient and coast exposure (macro land in 8
  directions at 0.6/2/6 km) are per-vertex data (CUSTOM0), computed as pure functions of world position (no seams).
* Lakes cut the wave set by fetch (√area); rivers get flow-advected gradient-noise ripples with along-flow smear and
  speed/depth-driven whitewater. Wind waves: six short waves fanned around the wind with noise-warped phases and gusty
  amplitude (value-noise slopes looked blocky; replaced by gradient noise).
* Foam: one swirled bubbly pattern revealed by a per-source foam amount with soft edges (cell-edge patterns read as a
  net and were dropped). Swash film alpha ramps over ~0.2 m and fades over the sheet's extension (COLOR.a), so the
  film no longer ends on triangle edges.
* Swimming now evaluates waves in scene-local coordinates like the shader (it used absolute ones, which drifted after
  a float-origin shift — also for classic); experimental surface mirrored on the CPU (WaterShore.Height).
* tools/water_test.gd: a beach/lake/river harness rendering either style in seconds (a full world render takes ~5 min).
* Details and comparison spots: docs/WATER_EXPERIMENT.md.

## D48 — Water experimental 2: spectrum ocean and layered foam (2026-10-06)
* Tom found the max sea state "big but calm" and sent Sea of Thieves references. A third opt-in style (classic and
  experimental untouched): SpectrumWaves.cs — 32 Gerstner waves from a JONSWAP spectrum (γ 3.3), Hs 0.4 + 6.8 s^1.5 m,
  peak wavelength 9 + 62 s^1.2 m (stylised: ~2× real storm steepness; physically scaled 200 m storm swells read as slow
  hills), spread 0.3–0.85 rad widening for short waves and storms, swell at +0.85 rad, per-wave kA ≤ 0.3, Σqk A =
  0.6–0.96. Wave groups: a slow noise multiplies all amplitudes (same formula on the CPU). Uniforms waves2/wave2_qp/
  wave2_hs; Atmosphere resends all wave sets when the water style changes.
* Whitecaps: with 32 mixed waves the Jacobian rarely folds, so high-and-steep crests are the main source; plus wind
  lanes (anisotropic noise along the wind), storm foam fields, folds.
* Foam layers: surface foam (cover × max(body, cell-edge lace, speckle); strong foam solid with holes, weak foam lace),
  milky under-foam (wider, tints the water body and hides the bed), shading; anisotropic along drift; lace fades to its
  average beyond ~35–160 m. A debug_foam uniform shows amount (red) and foam (green) for tuning.
* Shore-wave hand-over from 19 m (experimental: 14 m), WaterShore `wide` variants for the CPU mirror.

## D49 — Round 11: rock collision hulls; experimental 2 sea rebuilt (smooth storms, regional directions) (2026-10-06)
* Tom (build 16): standing on rocks he floated above them — rock collision was a sphere of 0.8 × the mean scale, much
  taller than the flattened rocks. Now each rock gets a convex hull of its own mesh vertices through the instance basis
  (RockMeshes.HullPoints, thread-safe, no rendering objects).
* Tom: storms not big enough, wanted "different levels of storm, preferably smooth, from calm water to huge waves",
  crisper crests, and "waves on all water bodies go in the same direction". Noor's notes (open sea follows wind/swell,
  shore waves turn gradually and not every crest hugs the beach, calm = long soft swell, storm = big swell plus chop,
  lakes gentle, rivers follow the flow) agree and were folded in. Done in experimental 2 itself (Tom asked for these
  fixes there); build 16 (`defef2c`, docs/SNAPSHOTS.md) keeps the previous experimental 2, classic and experimental
  are untouched.
* SpectrumWaves: 64 fixed waves — 52 wind-sea waves on a fixed wavelength ladder 1–260 m with golden-angle directions
  (the whole compass) and 12 swell waves 30° apart at 120/174/252 m. Only amplitudes depend on the sea state: re-picking
  wavelengths for each sea state shifted every phase (a 1% wavenumber change at 1 km is ~1 rad), so storms popped
  instead of growing; now a sea-state step only rescales (tested: ≤ 15 cm for 0.01). Wind sea Hs 0.15 + 14.1 s² m, swell
  Hs 0.45 + 1.6 s m (calm = long soft swell), peak wavelength 9 + 130 s² m, choppiness 0.62 + 0.3 s.
* Regional headings: weight cos^m(angle to the local heading), m = 10 − 8.4 s (narrow calm, confused storm); local
  heading = wind + regional turn (sea: noise over 8 and 2.5 km, ±~1 rad; lakes: their own field over 3 km and 0.9 km);
  swell weight cos^24 to a swell heading field over 20 km, independent of the wind. Amplitudes renormalised per point
  (wind sea and swell separately), so Hs is the same everywhere (tested). Headings and norms are per-vertex varyings.
  The shader follows the live wind, so wind turns no longer reconfigure the waves.
* Crisp crests: choppiness share ∝ k²A³ (mostly to the biggest steep waves), Σ q k A = chop, divided by the group
  factor where groups raise the waves (before, high wave sets could fold).
* World anchored: phases include k·d·origin (mod 2π, in double on the CPU), regional fields and groups use world
  coordinates (world_origin uniform), so the sea no longer jumps when the scene re-centres every 1.5 km.
* Shore (Noor: no perfect conformity): open-sea waves keep 40% (was 25%) into the shallows at their own angle over the
  shore-facing waves; extra crest-phase noise so segments lead or lag; breaking depth ratio 0.62–0.92 by noise, so the
  foam line is irregular.
* CPU mirror: Newton inversion with the analytic Jacobian (plain iteration crawled at Σqka ≈ 0.9), groups sampled at
  the rest position like the shader; height error ≤ 2 cm at ~14 m seas.

## D50 — Round 12: experimental 2 as a system; Noor's ground textures as an option; ragged rock edges (2026-10-06)
* Tom: "the best water so far, definitely keeping". Noor's review: foam too aggressive for normal weather, huge
  continuous white masses, largest swell should be broader, crests should organise toward the shore near land, calm must
  keep the quality, and "do not simplify this shader": one water, parameters by weather (calm → breezy → rough → storm)
  and by place (deep → coastal → shallow → breaking).
* Weather: open-water white water is gated by the sea state (caps from ~0.25, tops from ~0.3, lanes from ~0.55, foam
  fields from ~0.75), times a "life" noise (caps form and fade over seconds) and a fragment noise along the wind (pieces,
  not sheets); below breaker strength the foam reveal itself comes in streaks. Storms keep dense foam. Aerated crests
  from 0.4. The sea-state setting now names its range (calm < 0.2, breezy < 0.45, rough < 0.75, storm).
* Swell: 150/218/316 m swell waves and a 300 m longest wind wave; swell Hs 0.5 + 2 s.
* Coast (Noor's shore_factor): coastal = smoothstep(20, 4, depth) × gentle bed slope (seas only, not rocky coasts);
  both headings rotate toward the uphill bed direction by 0.85/0.95 × coastal and the wind-sea spread narrows
  (m → 16). Because only wave weights change (fixed wave set), the rotation is smooth however quickly it varies; the
  contour shore waves still take over in the last metres. CPU mirror: SpectrumWaves.Coastal / Headings(…, coast).
* Ground textures: Noor's 16 seamless pixel-art textures (Assets/Terrain/Noor, 512 px) as a switchable ground style
  (fx.ground_textures: current default / Noor), like the water styles. GroundTextures.cs: a Texture2DArray at 256 px
  (art pixels ~2.5 texels, ~8 m per tile, nearest + mipmaps) and per-layer mean colours. Biome-coloured surfaces (grass,
  sand, snow, dug soil, beach sand) use the texture as detail (texture / mean, the biome colour's average unchanged);
  materials (forest floor, mud / wet mud, gravel, moss, peat, gentle rocky ground, mountain scree, river and sea beds)
  use Noor's art up close, fading to the usual colours by ~200 m (far forests and coasts unchanged). Two rotated copies
  blended by slow noise hide the tiling. Mud turns to Noor's wet mud near the waterline and in rain. Ice and volcanic
  rock are loaded for later (frozen lakes, volcanoes). Cliffs keep the bitmap rock looks. Classic speckle detail drops
  to 30% under Noor's textures.
* Tom's "blocky wet ground" on his rocky coast was bare rock (rocky-shore exposure, a per-vertex amount) showing through
  grass with triangle-straight edges. The rock threshold now also uses the rock texture's brightness (stones show
  first) and a few-metre noise: ragged edges in both ground styles.

## D51 — Round 13: dug water joins rivers softly; water reflects the real sky; calmer ripple reflections (2026-10-06)
* Dug holes filling from a river: LocalWater redraws river/lake cells within 3 cells of simulated water so the sheets
  join; that overlap ended in 0.5 m stair-steps and had no biome tint (clear turquoise squares over a tinted, foamy
  river). ChunkView now reports a join weight (1 near the simulated water, fading to 0 at 3.5 cells), written to the sim
  mesh's COLOR.a (the experimental shaders' edge fade), and the sim mesh carries the biome water tint (UV2) from
  TileBuilder.WaterTintAt at the chunk corners. Classic water ignores COLOR.a (unchanged there apart from the tint).
* Night: the water's sky colours (sky_horizon / sky_zenith) were never set, so every water style reflected a daytime
  sky at night (lakes glowing blue-white). Atmosphere.UpdateWaterSky sets them each frame from the sky shader's own
  colours and day factor (sin(sun) × 4 + 0.35, 0.08 … 1), sunset warmth near the horizon, the biome mood, and storms
  (greyer, darker). Applies to all three water styles (a bug fix).
* Windy lakes (Tom: "this element is annoying and too strong"): the fine ripple facets tilted toward the horizon and
  mirrored the bright sky as hard white streaks. Experimental 2's Fresnel now uses a softened normal (big waves plus 45%
  of the ripples); glints and refraction keep the full normal. Ripple and chop wind response lowered (0.35 → 0.22,
  0.08 → 0.05); far chop fades (it only shimmered at the horizon).
* Aliasing: Tom's "annoying" pattern was mostly moiré — at grazing angles one pixel spans metres of water along the view,
  and short waves aliased into rings and bands around the camera. Experimental 2's cut-offs (spectrum waves, ripples,
  chop) now use the pixel footprint along the view (dist × 1.2 mrad / grazing), not distance alone.
* Rivers: rapids come in patches drifting with the current instead of one white sheet over a whole fast river; the
  general moving-water streaks are lighter.

## D52 — Round 14: terrain revision 13 (no perched tributaries); Noor's river direction (2026-10-06)
* Tom's desert river (Mountain kingdoms 42, ~45350, 136120): walls of water and a clear patch with straight edges. Two
  side rivers (surfaces 314.0 and 313.1 m) ran for ~100 m across the main river's valley floor (310.5 + 0.9 bank =
  311.4 m, flat) before joining: each river carves its own valley and the deepest carve wins, so the main valley floor
  replaced the side rivers' banks while they kept their own water levels 2–3 m above the dry floor.
* Revision 13 (TerrainSampler): for each river at a point, the lowest floor the other rivers carve there caps its
  surface at that floor − 0.3 m (never below the other river's own water, smooth weight on how much they carve). A
  tributary crossing a floodplain flows at it and drops down the valley side as rapids; rivers on high ground are
  unchanged. Test: 86 → 0 dry points beside river water lying > 0.5 m below it at Tom's spot. Revision 12 frozen as
  terrain-build19.json (with the build 19 biome catalogue); the current-revision fingerprints happen to be unchanged
  (the fixture grids cross no such confluence).
* The clear patch was the water view redrawing river cells next to rain water pooled on that sub-river floor; with a
  real bank the rain drains. LocalWater now also needs 3 cm of standing water on undug ground before it redraws a river
  edge (test).
* Noor's river direction ("rivers are water with a destination"): docs/RIVERS_PLAN.md — agreed; plan: current field
  across the channel (banks, narrows, bends), river layers incl. standing waves and wind waves on wide rivers, current
  plumes and wave–current meeting zones at mouths, wakes from relative velocity (player/creatures/boats/debris), baked
  obstacle wakes.

## D53 — Round 15: rivers as moving water (RIVERS_PLAN steps 1–5, experimental 2) (2026-10-06)
* Current across the channel (TileBuilder.Flow): speed × (depth / deepest water within ~6 m)^⅔ (Manning), 0.2 … 1 —
  lazy shallow margins, fastest over the deep line.
* River surface: the flow pair plus a broad layer at ~0.55 × the current (different speeds and scales); standing waves
  in fast shallow water (crests across the flow at λ = 2π v²/g that stay put, white tops, in patches); bank turbulence on
  shallow moving margins; wind waves on wide rivers (fetch = the reach's mean width, CUSTOM0.w), steeper against the
  current.
* Mouths: the current continues into the lake/sea down the gradient of the river-water share (plume), speed
  1.1 × plume^0.7, joined to the river by the smoothing; the shader blends flow ripples in by current strength, and
  where the wind sea or the incoming shore waves run against it adds confused chop and broken foam (stronger in rough
  seas). Foam drifts with the plume.
* Wakes (Wakes.cs): the player leaves disturbances (every ~0.15 s; strength from the speed relative to the water =
  velocity − local current); the shader draws each as a ring of ripples spreading at ~0.85 m/s while carried by the
  current and fading over ~4 s, plus a splash: a moving swimmer leaves a V, someone standing in a river a downstream V,
  without any fluid simulation. 24 points, only looked for within 45 m of the source.
* Rocks in rivers (TileBuilder.ObstacleWakes): for river vertices around rocks whose base is under the water, the sea's
  shore-data slots hold (downstream, across, radius); the shader draws a pressure bulge upstream, V-wake arms (narrower
  in fast water), a turbulent core with alternating eddies, and foam in fast water. (GLSL: pow(x, 2.0) with x < 0 and
  exp of an unbounded argument gave NaN sheets in testing — squares and clamped arguments now.)
* Sky ideas for the next round: docs/SKY_IDEAS.md.

## D54 — Round 16: water reflects the real sky; twilight, rainbows, halos, auroras, shooting stars (2026-10-06)
* Tom: "that reflection is a bit boring, bland when there's a lot". The water reflected a two-colour gradient. Now
  experimental 2 traces each reflected ray to the sky's own cirrus and main cloud layers (same texture, heights and
  wind drift as Sky.gdshader, shared by Atmosphere.ShareClouds; cloud_state/cloud_layers globals), lit by the sun and
  the day/night sky colours, smeared on rough water. SSR still wins where it hits the landscape.
* Twilight from the true sun (new global sun_true; the directional light stops at −4°): a red-orange band toward the
  sun (9° … −7°), the Belt of Venus with Earth's shadow rising under it on the opposite side (4° … −7°), the blue hour
  (2° … −11°), and clouds lit from below (orange → pink, toward the sun most), in the sky and in the water's reflection
  (same formulas). No sun disc below the horizon.
* Optics: rainbows opposite the sun as rain clears (rain_wetness, storm easing, sun 0–42°): primary 40.5–42.5°,
  secondary 50.5–53.5° reversed, Alexander's dark band, brighter inside; 22° halo and sun dogs where cirrus actually
  is (sun dogs move out as the sun rises, red toward the sun).
* Night: auroras (global aurora: latitude > ~50° fading in to 68°, dark clear nights, activity per night; curtains toward
  the pole, two patchy folded curtains with irregular rays, green lower edge into violet); shooting stars (a chance every
  6 s, under a second each).
* GLSL lesson (also fixed in the existing Milky Way band): pow(x, 2.0) for x < 0 is undefined → squares.

## D55 — Round 17: cloud types from the weather and the land (2026-10-06)
* Tom approved SKY_IDEAS item 3. Each type is a quantity from the simulation, not a label: Weather derives cumulus
  (hour 10–20, temperature, annual rain, broken sky, no rain), distant storm (a front over the thunder threshold 2–6 h
  ahead → upwind, 2–5 h behind → downwind; or air-mass storms on hot wet afternoons, ~half of days) and mackerel (rain
  3–9 h ahead, still dry here) — all eased over ~40 s. WorldLab finds the highest peak 5–23 km away every 4 s; a lens
  forms over it with relief > ~450 m, wind > ~6.5 m/s, dry air, on ~2/3 of days.
* Rendering (CloudShapes.gdshaderinc, shared by the sky and the experimental 2 water's reflection): far clouds are
  drawn on vertical planes facing the camera at their distance, sunk by the Earth's curvature — cheap and exact enough
  kilometres away. Towers are built from round puffs (three per level, narrowing up, a dome on top) whose blended ball
  normals, a bumped detail normal and darkened creases give the cauliflower look; noise outlines alone looked like
  shrubs. Cells live in slices of the horizon (two rings, 13–42 km and 30–72 km) and each lives 7–11 minutes: grows,
  stands, dissolves, replaced elsewhere. Storm cells: tower + anvil (flat sharp top, streaky drawn-out underside sagging
  toward the column, spread downwind) + slanted streaky rain shaft; lightning from Atmosphere (a cell index and
  flicker in cloud_types.w) lights a spot inside, and bright flashes draw a bolt under the base. Lenticulars are real
  ray–ellipsoid intersections (four overlapping thin plates, long across the wind), so they look right from any side.
* Order: far clouds are composited after the flat deck; low in the sky they stand in front (the deck's thin slivers
  otherwise sliced the towers into bands), above ~15° the deck covers them.
* The sky's clock is now cloud_more.z (a global) instead of TIME: TIME in a sky shader makes Godot re-render the
  radiance cubemap every frame (twinkling, auroras and meteors used it since build 21).
* Not done: fog banks off the sea (needs the mist system to move offshore), towers in the volumetric (quality 2) deck.

## D56 — Round 18: volumetric clouds with real volume and colour (2026-10-06)
* Tom on build 22: the far towers "look flat" and "made of spheres, very regular"; the volumetric clouds "lack detail,
  contrast and colours"; clouds may be smudged or crisp depending on the wind ("we can fake it"). References: towering
  cumulus with blue-grey shadows, sunset clouds lit pink.
* Cause: the towers were cards facing the camera with ball-shaded puffs; the old volume was a slab from the 2D map with
  one detail texture and a fixed thickness.
* Now (Cloud quality = volumetric): a tiling 3D noise (CloudNoise3D.cs, 64³ RGBA, built at start-up: Perlin-Worley
  billows + three Worley octaves, all periodic) carves the clouds; the 2D cloud map (same as the flat layer and the
  ground shadows) only says where cloud is and how high it grows (thick parts higher; on cumulus afternoons the cores
  tower to ~7 km), read through a 3D warp so sides bulge instead of standing as walls. Domes round off near the top.
* Light: the sun (moon at night) traced through the cloud in six growing steps; three orders of multiple scattering so
  thick cloud is grey, not black; forward/back phase mix (silver linings toward the sun); "powder" darkening of
  sunlit faces seen from the shade; ambient from the zenith colour above (blue shadows) and from the horizon and the lit
  ground below; sunset light (the existing underlight) on the bases; aerial perspective toward the sky colour.
* Wind (faked, no simulation): wind speed blends extinction (calm: dense, crisp cauliflower edges) and the fine
  erosion (wind: stretched 3.5× along the wind, softer — smudged, streaky), and towers lean downwind with height.
* Cost: steps grow with distance (40–450 m), half resolution, empty columns stride; the far flat towers are off in this
  mode (the volume grows its own), far storms and the lens stay behind it. The water still reflects the flat layers.
* The other qualities are unchanged; volumetric stays "experimental" until Tom has seen its frame rate.

## D57 — Build 23 bugs: black fog, sea seams; F9 debug dump (2026-10-06)
* Black smudges at dawn (Tom: gone with the fog off): Godot's volumetric fog ignores ambient light by default, so mist
  in shadow rendered black. VolumetricFogAmbientInject = 1. Also: cloud shadows (a decal darkening the ground) now fade
  out with a low sun (3°–18°) and under overcast — at dawn they made black patches stretched across the land.
* Sea patterns (Tom: triangle-edged patches on calm water; a "wall" in a storm). Found by rendering each input as a
  colour: all were smooth, but the crest height jumped. The coastal turn of the wave headings turned by angle the
  short way round; where the shore lay straight behind the wind that angle flipped from +180° to −180°, so a line
  across the sea separated waves turned left from waves turned right. Now the headings blend as vectors (shader and
  SpectrumWaves.TurnToward, same formula). Also: the shore direction comes from the coastline's large shape (macro land
  gradient) instead of the local bed slope (noise on gentle shelves), the slope is measured over ~50 m, exposure
  changes smoothly with how far inland a probe lands, and the shore data fade out toward 25 m instead of stopping.
* F9 writes user://debug/dump-<time>.txt + .png: version, GPU, world (type, seed, parameters), position, view, time,
  weather, cloud types, wind, sea state, every setting, and a ready command line (--preset --seed --at --view --day
  --hour --fly-height and all --set) that rebuilds the scene for a --world-shot (new --day arg). --dump does it after a
  scripted shot.

## D58 — Round 19: weather you can see coming, mountain clouds, overcast mood, contrast (2026-10-06)
* Noor's list (build 23): more contrast and weight, high wisps moving differently, banks on mountains, haze where the
  clouds meet the horizon, a real overcast mood, isolated storm towers, the wind pushing the field coherently, weather
  visible from far away. Tom: more colour variance.
* Approaching fronts: Weather.FrontHours/FrontStrength (the next rain within 8 h, from the same front signal). The front
  edge sits upwind at ~9 km per game hour of lead time and becomes visible from ~70 km. Drawn (Sky.front_wall) as one
  object on a vertical curtain at its edge: a dark slate bank with rounded billowing tops (two rows of domes; taller
  towers for strong fronts — thunderstorms) and slanting grey rain under it to the ground. Nearer clouds stay in front;
  nothing beyond shows (the volume's march stops there). Oblique, far parts fade into the haze. Tried first as extra
  mass in the volume: buried by nearer clouds and washed out by aerial perspective; a flat layer cannot show its height.
* Mountains: WorldLab samples a 64 km relief map (64², macro heights, windward climb for the current wind) every 12 km
  or ~25° of wind change; the volume gains cloud over high and windward ground with its base lowered toward the ridges.
  The volume's base is now a fixed height above the sea (on a mountain the clouds come down to you). Limitation: the sky
  is drawn behind the terrain, so clouds wrapping a slope in front of the player need fog volumes (later).
* Overcast (coverage > ~0.7): the sun weakens and flattens, ambient drops, haze thickens (Atmosphere "gloom"), and the
  full deck gets thick and thin patches and a lumpy base (darker where dense), faded with distance (the 3D noise would
  repeat visibly near the horizon).
* Contrast and colour: denser cores, weaker multiple-scattering orders, sky light used up deep inside (cool slate),
  warmer sunlight, warm ground bounce on the bases, stronger aerial perspective toward the horizon.
* Already in place from earlier rounds: high cirrus on its own slower, veered wind; the volume, cirrus and low clouds
  each drift with their own wind (coherent fields, no in-place churning).
* Bug found on the way: the mountain base lowering applied everywhere, so over the sea the base fell to ~175 m and every
  cloud became a tall plume. The base now only comes down where the land holds cloud.

## D59 — Round 20: Tom's debug dumps (rivers, fog, wetlands) (2026-10-06)
Tom sent 14 F9 dumps from build 25. Each was replayed from its Reproduce line (weather forced off for water, on for
fog), and for the water also as if the game had run 35 minutes (TIME + 2100 s), because that is what Tom sees.
* **River "circles… not moving"**: one bug class, three instances. An expression mixing a direction or scale that
  changes from place to place with a large number (scene position, TIME) winds into arcs and stripes:
  * standing waves `kk * dot(p, fdir)` → evaluated in 20 m local frames blended between grid corners;
  * every river noise scrolled by `current * TIME` (foam patches, pulses, bank turbulence, mouths, rock wakes) →
    `flow_noise`/`flow_gnoise`/`foam_flow`: two copies scrolled over a short cycle and cross-faded (the method
    flow_slope already used). At TIME + 2100 s the old foam was a field of hairy arcs; the new one is drifting patches;
  * river foam was pulled into streaks in the local current's frame (`dot(q, dn)` with q ≈ position + drift·TIME) →
    unrotated; streaks come from a second tap up the current. The sea keeps the rotated streaks (the wind is one
    direction everywhere).
  Rule for later shaders: never multiply a varying direction/speed by TIME or by a scene position.
* **Rock wakes** now carry a weight per vertex (fades at the wake's ends and where a second rock is close; only rocks
  breaking the surface count) instead of hard-edged per-triangle wedges.
* **White strips along river banks**: the waterline contact foam spanned 14 cm of depth on rivers, a wide strip over
  shallow bank shelves following the terrain's triangle edges → 6 cm. Riffles fade out in the last 8–35 cm.
* **Water body codes**: sea 0, river ⅓, lake ⅔, pond 1 (were crowded together); river samples below the sea at a mouth
  become sea (bank vertices too), so the seam between river and sea water is gone. The test uses the world's sea
  level: it used the level of an ocean sample in the same tile, so a tile holding only the inner estuary kept the river
  code and drew a seam along its edge.
* **Verification lesson**: Godot runs the last built C# assembly; the first round of replays still ran build 25's C#
  (terrain revision 13, old tile codes) and showed the bayou channels unchanged. Rebuild (`dotnet build
  Thornwake.csproj`) before any replay that tests C# changes.
* **Fog "only silhouettes… a single colour"**: Godot height fog fogs a point by its depth below FogHeight, not by its
  distance, so from a mountain a valley hundreds of metres below went solid grey. Density ÷8.5, mist ×0.75, mist
  volume and wisps thinner. The cloud base stays ≥ ~1 km above the player (the sky is drawn behind the terrain, so a
  base just overhead on a mountain made a grey lid and a cloud wall at the horizon).
* **Bayou/marsh "straight channels" (terrain revision 14)**: two causes. (1) The pool size varies across biome
  borders, and noise at position / size races through its pattern far from the origin (~4 cycles/m at 236 km): hair-
  thin parallel stripes. Now evaluated at fixed sizes on a half-octave ladder and blended. (2) Near the shore the bed
  was within cm of the water, so the eroded relief (parallel gullies downhill) decided what was water. The relief now
  fades at the shore and pools start 12 cm deep. As the whole mask is now water, the cover padding drops from ×1.3 to
  ×1.15 (marsh 55 %, bayou 41 %, fen 9 % in the test squares). Build 25 terrain stays reproducible (revision 13 +
  fixtures `*-build25.json`).
* Not changed: river connections (Tom: they look good).

## D60 — Round 21: rolling ground mist (2026-10-07)
Tom: "currently it had the same density everywhere… maybe some rolling slow turbulence would help."
* The mist patch volume (Mist.gdshader, a 420 m fog box following the player) now samples the tiling 3D cloud noise:
  ~150 m **banks** drifting with the wind and slowly forming/dissolving, a per-bank **depth** of 3–18 m with a lumpy top,
  ~20 m **billows** warped by a slow 90 m flow, drifting faster than the banks and rising/sinking (rolling), and fine
  detail fraying thin edges. The even height fog drops to 30 % when mist patches are on (it only fills in).
* The 3D noise channels sit in a narrow band (Perlin-Worley 5–95 % = 0.45–0.77); thresholds over 0–1 gave one even
  block of mist. Every use is remapped to the measured band.
* Bug: the mist volume followed the ground with an 8 s lag even across teleports, so after map travel it stayed buried
  or hanging at the old height for a long time (in replays it was 130 m underground). Jumps over 60 m now snap.
* Fog voxel grid 64³ → 96³ (finer billows near the camera; small GPU cost).
* Scripted screenshots switch off temporal fog smoothing (at ~1 FPS it was still fading in when captured).

## D61 — Round 22: vegetation as populations (2026-10-07)
Noor's plan (docs/design-inbox/NOOR_VEGETATION_POPULATIONS.md) with her and Tom's sprite packs.
* **Assets**: 28 pixel-art sprites in `Assets/Flora` (12 grass/tall grass/wild wheat, 8 shore and floating plants,
  8 underwater plants), cropped to the plant, bottom-aligned on a square, 1254 → 256 px; one Texture2DArray, one
  shader (Flora.gdshader): crossed quads (upright, underwater) or a flat quad (floating), per-instance tint and
  custom data (layer, motion, phase). Grass, shore plants, floating leaves and underwater plants: one draw each per tile.
* **Placement** (GroundCover.Flora): the existing hard rules decide where plants may grow; three noise scales decide
  how many: macro lushness (~170 m), a domain-warped patch field (7 m or 24 m clumps, the scale itself chosen by a
  ~90 m region noise and blended, never a varying wavelength), and the candidate's own scatter. Between patches the
  cover stays sparse-to-normal (never a bare lawn); dense patches keep holes.
* **Patch identity**: each patch (a warped 8 m or 22 m cell) draws a community by habitat: sparse short grass;
  short grass with odd tall tufts; thick lush grass; grass with wild wheat (patches ripen green or golden); a stand of
  tall grass; wet meadow (near water / wet biomes). Reed beds, cattail stands and rushes with flowers along still and
  slow water, clumped (squared clump field), standing into the shallows.
* **Water plants** in fuzzy depth bands: lily pads, water lilies and duckweed rafts on ponds and lakes (0.2–3 m);
  submerged plants on lake, pond and river beds (shallow vs deep sets; rivers: eelgrass, algae on rocks); sea:
  seagrass meadows (0.5–6 m), kelp forests (2.5–20 m, more on rocky beds, capped below the surface), seaweed on rocks.
* **Ground**: the terrain's UV2.x now carries the same grass cover (the height above sea comes from the world
  position), so the ground under dense patches is richer and under sparse ones a touch drier — the patch pattern
  continues past the grass draw distance and lines up with the sprites up close.
* **Look**: the painted sprites were brighter and more saturated than the terrain (lime grass, orange cattails under
  the saturation setting): albedo × 0.64, a quarter desaturated, weaker translucency glow.
* **Count**: fewer instances than the classic tufts at the same setting (a meadow: 315k vs 440k), 4 triangles each.
* **Setting** "Grass and plants": plant populations (default) / classic tufts (the old look, for comparison).
* **Build 29 follow-ups**: tufts are three planes at 60° leaning ~14° out (two flat cards read as lines from a high
  camera); the placeholder bog shrubs give way to sprite sedge/rush meadows up close; floating and underwater plants
  are drawn in 32 m quarters with range floors (100 m / 70 m). A visibility range is measured from the node: one node
  per 64 m tile with Tom's 0.6× scatter distance (42 m) switched a whole seagrass bed off when turning the camera
  (it orbits the player) moved it ~7 m (dumps 20261007-122642/122651). Lake plants stay ~0.5 m deeper (wind waves).

## D62 — Round 23: colour and lighting pass, the "Look" setting (2026-10-07)
Tom: "the game in general sometimes feels very washed out … do you think HDR would help with blinding and spilling
light?" The engine already renders in HDR; what washed it out was the mapping to the screen and the extras on top
(soft-light glow over everything, strong bounce light and sky ambient filling the shade, aerial haze).
* **Setting "Look"**: natural (default) / classic (= build 29, unchanged).
* **Natural**: ACES tone mapping (white 6, exposure ×1.15) with saturation ×1.08 and contrast 1.06; glow only above an
  HDR threshold of 1.3, added (not soft-light) at ~55 % strength and without bloom over the whole image (no spilling
  light); bounce light (SSIL) .55 instead of .8; sky ambient .42 instead of .55 (shade reads as shade); aerial haze,
  base fog and volumetric fog densities ~25–40 % lower. Meadow test (dump 214248) against classic: same brightness,
  saturation +11 %, contrast (value spread) +22 %, a bluer, less milky sky.
* **Tried and dropped**: AgX tone mapping (Godot 4.5's AgX desaturates: the meadow lost 27 % of its colour and some
  contrast — the opposite of the goal); eye adaptation (auto exposure lifted the overcast meadow by ~25 % and washed
  it out again). Eye adaptation may come back later with tighter limits, tested in game rather than in stills.

## D63 — Round 23: water experimental 3, a GPU FFT ocean (2026-10-07)
Tom (with a Blender ocean-modifier render): "I like the choppiness of these waves, they are kind of crisp … aiming for
Sea of Thieves water style." Experimental 2's 64 summed waves cannot get there: summed sines stay smooth and a sharp
crest needs hundreds of them.
* **Tessendorf FFT** on the GPU (Game/Rewrite/Ocean): three cascades of 256² (480 m, 59 m, 7.9 m tiles, carrying
  480–12 m, 12–1.6 m and 1.6–0.25 m waves: no wave counted twice), compute shaders for the spectrum at time t, a
  shared-memory inverse FFT along rows then columns, and an assembly pass writing displacement (λDx, Dy, λDz, foam)
  and slopes (dDy/dx, dDy/dz, λdDx/dx, λdDz/dz) as texture arrays sampled by the water shader.
* **Same sea**: JONSWAP spectrum (γ 3.3) on experimental 2's sea state (Hs, peak wavelength, swell height), a
  cos^2s spread (wider in storms) along the wind, plus a narrow 220 m swell 40° off it. Random amplitudes from a fixed
  seed (deterministic); frequencies rounded to multiples of 2π/600 s so the sea loops exactly every 10 minutes and the
  time can wrap without a jump (float precision). Re-weighting on a sea-state or wind change keeps the same random
  numbers, so the waves change without popping.
* **Choppy**: horizontal displacement +i k/|k| h pinches the crests (λ = 0.8 + 0.4 × sea state). Foam is born where
  the Jacobian drops below 0.55 (the surface about to fold) and fades over ~4 s, so whitecaps trail behind the crests
  (task 68, storm foam on the crests).
* **Shared code**: experimental 2's shader body moved to WaterSea.gdshaderinc; experimental 3 only defines FFT_OCEAN,
  which swaps the wave function for three texture reads (cheaper than the 64-wave loop). Shore waves, rivers, foam,
  lighting and reflections are the same code. The crest glow is ×0.45 in experimental 3 (its crests are broader).
* **Fading**: the 59 m and 7.9 m cascades fade once their longest waves are a few pixels (vertices) long; the big
  waves die toward the shore (the shore waves take over) and lakes carry only the short cascades by fetch.
* **Swimming and boats**: the CPU sums cascade 0's waves longer than ~20 m (displacement undone by fixed-point steps)
  with the shader's depth and exposure weights.
* **Fallback**: the Compatibility renderer (Run (old or office PCs).cmd) has no compute shaders: experimental 3 shows
  experimental 2 there.
* **Round 24 polish**: mipmapped displacement and slope textures (a compute pass writes each level through its own
  array view; vertices pick the level from their spacing): distant sea band-limited — from 260 m up experimental 2
  showed a checkerboard interference, experimental 3 none. Sea-state and wind changes fade in over 4 s (previous and
  new spectrum blended on the GPU; the CPU height blends alike) and the spectrum is rebuilt only on real changes
  (sea state ±.02, wind ±.1 rad). Lake chop grows with the wind (×0.6 at calm … ×3 in a storm): only the sea's short
  waves reach lakes, and those barely grew with the sea state.

## D64 — Round 24: underwater light — shafts and caustics (2026-10-07)
Tom (five diving photos): "do you think this will be possible to achieve? Those underwater shafts?" Tom then asked to
finish water before anything else (water focus: underwater light → experimental 3 polish → his notes → final style).
* **Shafts** (Underwater.gdshader): each pixel marches its view ray through the water (32 samples on "full", 14 on
  "simple", crowding near the camera: st ∝ u²). At each sample it follows the refracted sun ray (Snell, n 1.33) up to
  the surface and asks how much light that surface point focuses down to this depth. Henyey–Greenstein forward
  scattering (g .75): the fan is brightest looking toward the sun. Absorbed along both paths (red first).
* **Light pattern**: experimental 3 uses the real surface: the curvature ∇²h of the 7.9 m cascade (near the surface)
  blending into the 59 m one (deeper), a thin-lens focus 1/(1 + ∇²h·d/4). Crests are converging lenses, so the
  shafts move with the waves overhead. Other water styles: a drifting ridged-noise caustic net (thin bright lines).
* **The bed**: the same pattern at the bed depth draws the dancing caustic net on the ground seen under water; looking
  up inside Snell's window, the sun is a bright flickering spot.
* **Noise**: one frame, no history — interleaved-gradient jitter drew a diagonal hatching, white noise heavy grain;
  partial white-noise jitter, near-weighted samples and a pattern that blurs a little with distance settle it.
* **Setting** "Underwater light": off / simple / full (default full; the office PC's integrated GPU may want simple).
* **Not yet**: shadows of cliffs, overhangs or boats in the shafts (the terrain is a heightfield: no caves yet).

## D65 — Round 24: experimental 3A, sun blob, alpine vegetation, seabed digging (2026-10-07)
Tom and Noor (docs/design-inbox/THORNWAKE_EXPERIMENTAL3A_PROMPT.md, dumps 20261007-17xxxx/181232): keep experimental
3's waves; fix foam that reads as paint and swings back and forth, water too matte, far sea too smooth.
* **Experimental 3A** is a new water style (experimental 3 unchanged). The FFT foam field lives in its own ping-pong
  textures and is advected by the wind drift (~3 % of the wind speed) on the GPU; the shader reads it where the
  water is *shown* (rest position + displacement): read at the rest position it swung with every orbit — the
  "oscillating streaks". Birth threshold and lifetime grow with the sea state (a breeze: few short-lived caps; a
  gale: whitecaps that trail), the 7.9 m cascade hardly makes any (it made white chips).
* **Foam pattern** (foam3a): broken patches made of bubble cells on warped coordinates, threads of varying width with
  gaps, bubble clumps in dense foam, a solid core only in fresh foam; brightness varies inside (no flat white) and
  older foam lets the water through. No soft far-away cover, no wide stretch, no milky under-layer around old
  foam — those made the "combed paint" patches Tom circled. Far away the lace coarsens instead of blurring.
* **Optics**: stronger reflection in rough seas, small facets catch more sky (Fresnel on a less softened normal), a
  broad sun sheen under the glints, ~20 % clearer sea shallows, less diffuse "paint" in the water body.
* **Far sea**: anisotropic sampling of the FFT textures, the 59 m and 7.9 m cascades fade later, the drawn
  procedural chop halved on the sea (it blurred the simulated detail).
* **Sun blob** (dump 174752, natural look, glow 1.5, haze 2, low sun): isolated by switching effects off — mist
  no, glow yes. With the HDR threshold at 1.3 the bright sky and sunlit clouds around a low sun all glowed and
  merged. Natural: threshold 2.6, luminance cap 4, glow from the small blur levels only. Sun shafts gather only the
  disc and inner halo (they counted a hazy quarter of the screen as "sun").
* **Alpine** (dump 172215: 2.1 km, 4.6 °C, bare): the tree line (fixed 1.75 km) and grass line (fixed 1.7 km) now
  follow the climate in worlds with biomes — trees thin from +2 °C to −1 °C, grass from +1 °C to −3 °C. Worlds
  without biomes keep build 9's lines (fixtures unchanged).
* **Wide rivers in a storm** (dump 172621: glassy river between whitecapped water): rivers wider than ~40 m get the
  FFT lake chop and caps by their width (FFT styles). Not verified on Tom's world (custom type only on his PC).
* **Seabed digging** (dump 181232): the local water simulation joined its flat sheet over dug sea cells (meant for
  dug channels beside rivers): a calm strip over the storm waves. Sea cells are now flagged and never drawn over;
  the sea's own surface covers holes in its floor.
* **Debug dumps** now carry a custom world type (replayed with --type-file=): Tom's WAYFARER world could not be
  rebuilt from his dumps.

## D66 — Round 25: test sliders for view range and terrain detail, plant shadows, god ray contrast (2026-10-07)
Tom asked for smooth sliders to benchmark on his GPU (this machine renders on the CPU, so it cannot judge frame
rates), plus grass shadows and more visible god rays.
* **Terrain detail range** (×1–×4, whole steps): the hole radius of every LOD ring (k tiles; level 0 spans
  (4k+2) × 64 m). Whole steps because the rings nest on even tile boundaries. ×1 = build 32. At ×3 and above the detail
  rings outgrow the outermost ring, which then drops; the next ring covers farther, so the view gets a little longer.
  Checked headless: the streamer settles at every value (×1: 19 s, ×2 with ultra mesh: 100 s on this CPU).
* **Terrain mesh detail** (normal/high/ultra): cells per tile beyond level 0 ×1/×2/×4, capped at 128; skirts still
  hide the seams (render at ×2 ultra: no cracks).
* Grass and flora are still built on every level-0 tile and culled by visibility range, so a wider detail range
  also builds more plants (2.6× instances at ×2). Kept: building grass only near the player would leave tiles bare
  when walked into (tiles are not rebuilt by distance). Noted for Tom's benchmark.
* **Grass and plant shadows**: an option, off by default (shadow cost scales with the instance count).
* **God ray contrast** (0 = build 32): a first try gathered farther with a slower falloff, and the bright sky around
  the sun added up into the round 24 blob again (render). Now contrast, not light: the sun shafts compare each
  pixel's path with its neighbours rotated ±1.5° around the sun (brighter gaps, darker lanes; an open sky is
  unchanged), and the light beams subtract more of the even haze and boost the rest. It also raises the sun's
  volumetric fog energy (1→3) and anisotropy (.65→.85). Strength ceilings raised: sun shafts 3, beams 4.

## D67 — Round 25b: lake reflections, alpine cover, ground variety and relief (2026-10-07)
* **Reflections** (Tom: alpine lake mirrored nothing, even close to the cliff). Debug renders (exit reason, hit
  colour) found three causes: the march (32 steps ×1.18) ended at ~280 m; a fade over the step count dimmed hits in
  the last steps (the far shore) to nothing; and the material's SPECULAR made Godot add the plain sky's radiance on
  top, washing out what the screen-space reflection found. Now 48 steps ×1.22 (~16 km; medium 24 ×1.38, ~2.4 km),
  4-step refinement on a hit, fade only at screen edges, engine specular ×(1 − 0.9·hit), and the ray follows the
  softened normal (as the reflection strength) so wind ripples break the mirror instead of sending rays skyward.
  Classic and experimental 1 keep their own (backup) shaders.
* **Alpine**: grass with the cold from 0 to −6 °C (was +1 to −3), tree line +1.5 to −2.5 °C (was +2 to −1); the
  Alpine biome's TreeDensity 0.25 → 0.45 and Grass 0.85 → 1. Vegetation only — terrain fingerprints unchanged.
* **Ground variety / relief** (options, Noor ground only, default on; 0 = build 33). Bare patches come from data
  already per vertex (plant-field cover, the biome's plant amount, mountain share, snow, wetness), so no new vertex
  channel: soil, gravel when cold, sand when dry, moss when wet, tinted toward the biome's dry colour. Relief is
  derivative bump mapping from a linear-filtered copy of Noor's textures (the nearest-filtered one gives stair-step
  bumps), within ~25–70 m, plus roughness per ground and darker crevices. Textures and derivatives run in uniform
  control flow (no per-pixel branches), and the bumped normal is guarded against a zero vector.
* Note for later renders: replay `--fly-height` is above the bed — over a 110 m deep lake the camera was underwater
  (black frames), not a shader fault.

## D68 — Round 26: ghosting, experimental 4 water, ground parallax (2026-10-07)
* **Ghosting**: TAA reprojects with motion vectors; the water is transparent (no motion vectors, vertex-animated),
  so storm crests smear, and the volumetric fog's temporal reprojection trails behind moving things. Not fixable
  inside TAA, so choices: SMAA (Godot 4.5, spatial, no history) and FSR 2 (Godot's Scaling3DMode.Fsr2: temporal AA +
  upscaling); and the fog's reprojection amount as a setting (0.5–0.95, 0.9 = before).
* **Experimental 4** (a test, as Tom asked): EXP3A plus EXP4 — from sea state ~0.3 to 0.9 the screen-space hit
  weakens (×0.4), Fresnel ×0.7, the reflected light ×0.6 and the engine specular ×0.5; calm water identical to 3A.
  Render on Tom's storm dump: the silvery sheen gives way to the water's colour (−15 % brightness), shallows unchanged.
* **Ground parallax**: steep parallax (8 layers, 5 cm) on the grass texture, or soil where the variety pass lays bare
  ground (its weight estimated before the shift), within 12–30 m on gentle dry ground; the whole terrain pass then
  reads the shifted coordinate. The loop samples at an explicit mip (derivatives of the unshifted lookup, taken
  outside the per-pixel branch).

## D69 — Round 27: simulated weather, lightning and thunder, plant wind, storm visuals (2026-10-08)
Tom: "proper semi-realistic weather simulation, lightning storms and thunder with nice sound propagation… wind on
plants is broken… waves of grass… stormy clouds… distant rain visible… denser rain… raindrops on water… waves
pouring further onto the shore". Return point first: build 35 (`2ed21e8`, SNAPSHOTS); everything new sits behind
*Weather model* (classic = build 35).
* **Weather field** (WeatherField.cs): deterministic in space and game time, evaluated on demand (nothing stepped
  or stored, so teleporting and screenshots are exact). Two synoptic layers drifting at different speeds (systems
  deepen and fill), ridged frontal bands across the steering, and thunderstorm cells (one candidate per 30 km grid
  cell in a slower frame, a 2.2–3.8 h life per 8–16 h period, fuel = warmth × humidity × unsettled systems ×
  afternoon). Rain threshold from annual rainfall. Probe (`--weather-probe`): 2–3 % of the time raining at
  ~250 mm/yr, 12 % at 630, 31 % at 1080; up to 6 cells within 70 km.
* **Local weather** reads the field at the player (eased as before); distant storms, the mackerel sky and the rain
  forecast come from real cells and the field ahead. Surface wind follows the steering (±35°) plus outflow from
  nearby cells; the sea state builds from the steady wind over ~1.5 min and calms over ~3 (Sea state setting × 0.6
  as background swell).
* **Lightning** (Lightning.cs): strikes per cell at ~4 s / intensity²; midpoint-displacement bolts with branches as
  camera-facing ribbons (width ∝ distance, ≥ 4 m) and a held strike for screenshots; land flash ∝ e^(−d/5 km); a
  `lightning` global lights the sky toward the strike (a broad lobe close by, low and narrow far off, mostly lost in
  daylight). **Thunder** is synthesized per strike from the bolt's segments: each arrives at its distance / 343 m/s
  (the roll), weights by thickness / distance, rings ~0.3 s, five land echoes 0.4–3 s, a decaying envelope; a
  two-pole low pass at 70 + 3800·e^(−d/1.8 km) Hz (air absorption) plus a brown-noise body, a broadband crack under
  1.6 km; played after the delay from the bolt's direction at ∝ 1/d. Rain and wind sound from a generator stream.
* **Plant wind** (WindSway.gdshaderinc): gust patches advected downwind at 0.7 × the steady wind (C# integrates the
  travel, so speed changes never jump), lean = h·(1 − e^(−0.8·s²·(0.3 + gust)))·0.6, natural swing per plant
  (grass ~0.7 Hz, flowers ~0.7, shrubs ~0.45, crowns ~0.25), faint flutter, tip dip on the arc. The old version read
  the fast gust value (changing within a second) for every plant at once: the jiggle. The `wind` global now carries
  the steady speed in the simulated model.
* **Weather map** (WeatherMap.cs): 64 × 64 over 128 km, rebuilt on a worker thread every 2 s or 4 km (field.At is
  given its own scratch list). The sky takes cover from it (flat and volumetric), raises thunderstorm towers (up to
  ~5.2 km), and draws the low grey deck only toward rain; the far storm towers point at the strongest real cell.
  **Rain curtains** (RainCurtains.gdshader): 28 steps along each view ray from 1.5 to 60 km below the cloud base,
  rain × streaks (columns, leaning downwind) → a grey veil, darker under storms.
* **Rain**: 24 000 particles in the simulated model, ratio p^0.8 × (0.7 + 0.45·gust) × Rain strength / 1.6;
  near streaks fade within 1.2–5 m (close ones drew white poles). Raindrop rings: three cell layers, a ring and a
  first-instant splash as slope, within 35 m. Swash +0.55 m at sea states above 0.55.
* The Cloud speed setting multiplied the wind speed: with Tom's 4 the simulated sea saw 63 m/s. In the simulated
  model it only moves the clouds.
* The GitHub integration cannot create repositories (403): Tom creates the empty dedicated repo; this session then
  attaches it and pushes the history.

## D70 — Round 28: horizon land (2026-10-08)
Tom: "hide the hard cutoff of the terrain in the far distance — from a mountain top you see it". The streamed
rings end in a square (~20 km at the default Terrain setting) and the sky showed straight behind it.
* **HorizonLand.cs**: one mesh of 40 concentric squares (48 vertices a side) from the exact outer edge of the top
  ring (tiles cx ± TopRadius) out to ~100 or ~250 km, the squares growing geometrically; heights from the terrain
  sampler at half the local spacing, water flat at its level (sea/lake colours, smoother), land in the blended
  biome grass/dry colours by the biome's plant amount, darker for forest, rock by the slope, snow from the climate,
  a pale strip at the shore. The Earth's curve (d² − inner²)/2R keeps the join level and drops the far land below
  the horizon (true horizon ~180 km from a 2.6 km summit, ~250 km from 5 km up). A skirt 400 m down under the inner
  edge hides gaps against the terrain. Normal Godot fog fades it.
* Built on a worker thread when the top ring moves (~8 km), placed by the float origin each frame; screenshots
  wait for it. The first render showed nothing: the strips faced down and were back-face culled — the material
  draws both sides.
* Renders (2.5 km up, thin haze): the square plateau edge against flat teal becomes hazy land to the horizon; over
  open sea no seam.

## D71 — Round 28b: raindrop splashes, regional wind, shared lightning (2026-10-08)
Tom: "love the raindrops on water… could we also add that splash effect?" and, on "is the wind global?" / "how
heavy in multiplayer?", agreed ("ok sounds good") to a regional wind computed from the shared weather field and to
lightning every player sees the same.
* **Splashes** (RainSplash.gdshader, Atmosphere): 1800 GPU particles, 0.32 s each, emitted in a 24 m square at the
  water surface below the camera (WorldLab looks for the nearest water every 0.25 s). Each one is a billboard crown:
  a ring spreading out and a few droplets thrown up and falling back. Amount follows rain × Rain strength, fewer
  on rough water; tinted by daylight. Simulated model only, not in snow, and only within 60 m above the water.
* **Regional wind** (WeatherField.WindAt): the steering flow slowed to ~0.45 at the ground and turned by the
  systems; ridges/hills above the 4 km mean height up to ×1.7, hollows down to ×0.65; calm in the lee of higher
  ground 3–6 km upwind (to ×0.4); channelled along valleys; sea/land breezes from the land/sea 3 km either side
  and the hour. Deterministic in seed, position and game time, so every client computes the same wind with no
  network traffic. The player's wind (sea state, rain slant, sound) samples it every 0.5 s; a 48×48 **wind map**
  over 12 km (WindMap.cs, worker thread, a few ms per refresh) lets grass, plants and crowns read the wind at their
  own position (WindSway `wind_here`), carrying the player's storm gust and outflow ratio. Probe: a lake valley
  3.4 m/s while the ridges above had 8–12 m/s at 14:00; 1.3 m/s at 03:00.
* **Shared lightning**: each storm cell has a stable Id; strikes are drawn per cell per game-time slot
  (1.2 real seconds) from a hash of (Id, slot, k) with probability intensity² × 0.6, and the bolt's shape is
  seeded from the same hash. Two players under the same storm see the same bolt at the same moment (each hears it
  after their own distance ÷ 343 m/s). Cost: nothing extra per player — no strike messages needed.
* Classic weather model unchanged (one wind everywhere, wind map off).

## D72 — Round 29: sun blob, clouds v2, foam net (2026-10-08)
Return point before this round: build 38 (`2df30d8`, docs/SNAPSHOTS.md). Every change is an option or a fix that
keeps the previous look selectable.
* **Sun blob** (Tom: the sun "blobbing 80 % of the screen"). Reproduced with his build 33+ settings (dumps33: God ray
  contrast 1, sun shafts 3, light beams 4, glow 1.5) at 15:30 facing the sun: a white disc half the screen wide.
  Isolation renders: contrast 0 → clean; light beams 0 → blob stays; sun shafts 0 → mostly gone. Cause: God ray
  contrast raised the sun's volumetric fog energy to 3 and anisotropy to .85, so the haze around a low sun passed the
  shafts' brightness threshold over a quarter of the sky, and the shafts gathered it into the disc. Fix: the shafts
  gather only sky within ~8° of the sun (the disc and inner halo, however bright the haze); contrast now raises fog
  energy to 1 + 0.8c and anisotropy to .65 + .1c. Same scene afterwards: a natural haze glow.
* **Clouds v2** (*Cloud quality → volumetric v2*, ideas from SunshineClouds2, docs/SKY_IDEAS.md). The sky's cloud code
  moved unchanged into SkyCommon.gdshaderinc; the march was generalised (any camera height, a distance limit,
  minimum step) and CloudsNear.gdshader, a full-screen pass, marches the same volume from the camera to the scene's
  depth over geometry (the sky keeps its half-resolution march behind it). The cloud base is no longer kept ≥ 0.8 km
  above the camera, so clouds lie on the mountains, fill valleys below a summit and can be walked into. Ray offsets
  from interleaved gradient noise, moving every frame under TAA/FSR 2. Inside a thick deck the light is grey-white
  scattered sunlight (first renders: deep blue, then dark grey fog). Haze toward the horizon also when looking down.
  Not yet: amortised far clouds (item 2), the physical sky tables (item 3).
* **Foam net** (*Foam style → net*, Tom liked emilje/godot-water-shader's foam; look only, nothing copied). FoamNet.cs
  bakes a seamless 512² texture at start-up (warped Worley cells: round clear holes of different sizes, thick
  fluffy foam between, small holes in thick parts, faint cracks; a coarse and a fine net and patch noise). The
  foam layers sample it at ~8 m and ~3 m, the fine net taking over in fresh foam; whole patches thick or bare; the
  net shows where foam thins, fresh breakers stay solid. Three tunings by render (too wide → flecks → between).
* Tom's other water ideas (sea spray, intersection foam, water queries, spline water, bicubic normals, warped
  cascades) are planned in docs/WATER_EXPERIMENT.md.

## D73 — Round 29b: storm sky, biome skies (2026-10-08)
* **Storm sky** (Tom, dump fa9d900c, swamp in a storm: "they cover the whole sky and turn a bit darker, but just a grey
  darker sky doesn't build atmosphere"). The sky mixed a flat grey overcast over everything at 85 % of the storm
  strength, washing out every cloud. Simulated weather now draws a storm deck instead (SkyCommon storm_deck): a low
  deck (~900 m) with big swells of thick and thin cloud, rolls lying across the wind (taps smeared across it), a
  lumpy underside (bulges dark beneath), slate-blue near-black cores, thin parts glowing on the sun's side, darker
  under thunder; ragged scud (~450 m) stretched along the wind and moving at twice the deck's drift; a paler band
  where the deck ends at the horizon. All scales divide the low layer's 108 km wrap (no jumps). The storm here also
  sets the deck overhead (forced rain, H). Classic weather model unchanged.
* **Biome skies** (Tom: "don't seem to change anything"): the biomes' sky tints are near white (5–20 %) and were
  scaled ×.6 / ×1.4 — invisible. Now ×1.5 (subtle) / ×2.6 (strong; ×3.2 turned a desert sky mustard), and the tint
  also colours the sunlight (35 %) and the volumetric fog (60 %).
* **Audio tab** (Tom: "I like the sounds, wind especially; rain is good but could you soften it a bit, and an audio tab
  in the options"): a new menu tab with Master volume (the master bus), Weather sounds (all, the old setting moved
  here), Rain, Rain tone, Wind, Thunder. Rain tone low-passes the hiss (it was raw high-passed white noise) and
  quietens the hiss and the drops; default 0.35 (soft), 1 = build 39's crisp rain.

## D74 — The rewrite moves to its own repository (2026-10-09)
Tom: "keep this repo as is and make a brand new one for this version with all the files". `badsadcode/Thornwake_Rewrite`
(private) received the full history of `rewrite/main` (276 commits, same ids) as `main`; `badsadcode/Thornwake` stays
untouched. Work continues on `main` here. Tags for the return points could not be pushed from the cloud session (the
git connection refuses tag pushes); `docs/SNAPSHOTS.md` lists every commit to tag from GitHub if wanted.

## D75 — Godot 4.7.2 (2026-10-09)
Tom: "If you will be able to go back to the previous version, then go for it." The project moves from Godot 4.5.1 to
4.7.2 .NET (still .NET 8). Assessment and changelog notes: `docs/GODOT_4_7_UPGRADE.md`.
* **Return point**: branch `godot-4.5.1` (= `460d823`, build 40 plus docs) and the build 40 EXE (`SNAPSHOTS.md`).
* **Same look first**: `rendering/environment/fog/use_legacy_blending = true` keeps 4.5's fog blending (without it the
  god rays, haze and mist came out hazier and ~20 % brighter). Tom and Noor plan to rewrite the atmosphere from
  scratch, so no time goes into retuning the old one for 4.6's fog and glow changes.
* Changed: the SDK line in `Thornwake.csproj`, `NuGet.Config`, `TEST_*.cmd`, `tools/build.ps1`, `tools/bootstrap.ps1`,
  `tools/setup-cloud.sh`, `project.godot` (feature tag 4.7). The re-import rewrote 52 `.import` files (new importer
  options at their defaults) and added 51 `.uid` files Godot 4.7 wants for every script and shader. No game code changed.

## D76 — Round 30: benchmark, tree field with impostors, Display tab (2026-10-11)
Tom: tree performance first ("identify the actual bottlenecks … maintaining beautiful, dense forests is important"),
an automated benchmark for volunteers on many PCs, and a Display tab (native 1920×1080, window modes, ultrawide).
* **Benchmark** (`docs/BENCHMARK.md`): fixed scenes in one deterministic world, quality profiles, frozen time/weather,
  V-Sync off; per-frame frame/GPU/CPU/script/commit times, hitches, draw calls, memory, loaded content; then the cost of
  each object kind (own render layers, hidden instantly) and of each effect. results.json + summary.txt + CSV.
* **Measured** (`docs/PERFORMANCE_TREES.md`): sub-pixel 3D trees (≈590–1,900 triangles each) and ≈4,000 draw calls
  are the bottlenecks, not the forest density.
* **Tree field + impostors + cross-faded hand-overs**: 3D trees in 128 m cells with bigger batches, impostors baked from
  the real models in 1 km cells, dithered hand-overs on circles. Setting *Tree impostors* (default ~3.2 km); *off*
  keeps build 41's renderer exactly. Batch fills in one call (commit spikes).
* **Display tab**: windowed / borderless / exclusive fullscreen, monitor, sizes for every aspect ratio that fit, UI scale,
  keep-or-revert; stretch aspect "expand" so ultrawide screens get more room, not black bars. Fullscreen always uses the
  monitor's resolution (Godot does not change video modes); Render scale lowers the 3D resolution instead.
* Debug dumps' Reproduce lines fixed (custom worlds replay).

## D77 — Round 30c: collision back to build 43, landing on the real ground, a collision test (2026-10-11)
Tom, build 44: "when I'm walking towards a rock and I hit it, I get rubber-banded back … with the new collisions, I'm
able to go up on high slopes … the character is jittering on the ground … I'm not able to jump."
* **Build 44's collision is gone** (heightmap ground and shapes added straight to the physics server, `3af5bb5`/`a8d272c`).
  The ground is the triangle shape again and every trunk, rock, log and bush its own CollisionShape3D, exactly as
  build 43. What stays from build 44: collision is built *after* a tile appears, nearest tile first, and the ground now
  in eight 64 × 8 m pieces (1,024 triangles, ~1.5 ms each here) within the frame's 8 ms streaming budget. A whole tile's
  ground in one go cost ~18 ms (up to 44 ms): that was the hitch build 44 went after. The ground under the player waits
  for its collision, as before.
* **Landing on the real ground.** The collision mesh is the terrain sampled every metre, so at a cliff step (the
  ground drops metres between two grid points) it runs up to ~4 m above the exact terrain height. Teleports, map
  jumps and the "never fall through the world" net put the player on the exact height: under the visible ground, where
  the net then caught the player every frame (not on the floor: no jumping, jitter) or lifted the player up cliff
  faces. Now all three use the collision surface (a ray straight down; trunks, stumps, bushes and logs skipped), and the
  net only acts when the player really is below it.
* **Collision test** (`--collision-test`, `tools/collision_test.sh`, run before every build): in Tom's test world at
  three places, standing still (no jitter), jumping, walking and sprinting into a trunk and a boulder (stopped, not
  pushed back; walking up a boulder's side is allowed where it is gentler than 50°, like any slope), a slope steeper
  than 50° (not climbable), landing on a cliff step (standing on the ground), and every rock kind's hull. It picks its
  sites itself: clear, walkable approaches, boulders standing at least 0.6 m out of the ground (rocks are partly
  buried: a "boulder" whose top is 2 cm above the ground is not an obstacle).

## D78 — Round 30d: streaming without starving the main thread (2026-10-11)
Tom's build 45 benchmarks: flight 1 % low 25 FPS; single frames spent 35–41 ms on one 1,024-triangle collision piece
(normally ~0.7 ms) and up to 24 ms adding a forest tile's object shapes.
* **Fewer background builders at once** (`Background.Run`: tiles, tree cells, horizon, weather and wind maps): tiles
  cores − 2 (at most 12), tree cells cores / 4 (2–6). Before: cores − 1 and cores / 2, i.e. 47 CPU-bound jobs on Tom's
  32 threads, and the main thread lost its core mid-frame. (Build 46 also ran them below normal priority; build 47
  dropped that: Windows schedules strictly by priority, so on 4–6 core PCs the builders could starve behind the game's
  own threads.)
* **Collision steps**: ground in 1,024-triangle pieces, then object shapes in batches of 16, at least one small step
  per frame and more within the 8 ms budget; the ground under the player is what holds the player. *Settled* (what
  screenshots wait for) no longer includes collision; the benchmark and the collision test still wait for it.
* **Terrain and water mesh arrays** are converted to Godot arrays on the builder threads (half of a tile's main-thread
  mesh commit).
* **Quit**: the world scene collects .NET garbage when it exits (tens of thousands of wrappers finalised after
  Godot's C# layer shut down aborted the quit now and then).
* Settings unchanged. The `treedetail` results confirm the defaults (simplified tree shadows, full detail 140 m):
  `docs/PERFORMANCE_TREES.md`.

## D79 — Atmosphere 2.0 approved (2026-10-11)
Tom and Noor approved the revised plan (`docs/ATMOSPHERE_2_0_SAGE_FEASIBILITY_REVIEW.md` §10) to start after build 47
is tested and a rollback snapshot is secured.
* **Visual quality first**, stylized and slightly dreamy, varied (bright and welcoming to dark and oppressive), not
  photorealism; Valheim's forest light as inspiration, not a copy.
* **Freedom to replace** what does not work; prefer the simplest solution that convincingly reaches the look.
* **Baseline: Look natural (ACES)**; alternatives stay until compared visually. Tom provides reference images.
* **Forest rays**: both approaches (tuned native volumetric fog; canopy shadow map + own ray march) compared on look
  and total cost. **Clouds**: structure, lighting, near detail, silhouettes, mountains and horizon first; 1.7 ms is a
  target, not a constraint.
* **Five behavioural biome profiles**: temperate forest, plains, taiga, desert, swamp; they respond to weather, time,
  terrain, vegetation and local conditions. No permanent forest haze.
* **Iterative**: small milestones, each a Windows build with captures, moving-camera tests (forest walk, toward and
  away from the sun, lakeside, flying through clouds, mountains) and the benchmark; rollback points before significant
  rendering changes; pause for feedback before significant artistic decisions; 8–10 builds as a target, not a deadline.
* **Not another optimisation project**: then roads, settlements, wildlife, NPCs, resources, caves, gameplay.
* Known visual artefacts stay tracked (review §10) until fixed.

## D80 — Atmosphere 2.0 M0: capture suite (2026-10-12)
The milestones are judged on captures, so the captures must be repeatable: the benchmark gains an `atmosphere` suite
(ten scenes, fixed places, times and weather, in a biome-patch version of Tom's test world; scripted turn / walk /
flight moves; nine stills per scene in the results folder, HUD hidden). Scenes may name their own world and settings;
`--bench-scenes` runs a subset; `--find-sites` locates biome sites. Build 47 (branch `pre-atmosphere-2.0`) is the
baseline every milestone is captured against.

## D81 — Atmosphere 2.0 M1: light model 1 proposal behind the switch (2026-10-12)
*Light model* (`fx.light_model`) 0 stays build 47 exactly (sky contribution 1, exposure multiplier 1): the return
point. Model 1 is the M1 proposal for pause point 2, all numbers in curve tables in `AtmosphereLight.cs`: the sun by
phase (blue hour, golden hour, morning, high noon); a cool fill in the shade (12–30 % of the sky light replaced by a
blue tint by phase, near-neutral grey under overcast); and a narrow, scripted eye adaptation instead of Godot's auto
exposure (which washed out overcast): up to +0.5 stop in a closed forest (forest density around the player, sampled
4× a second) and up to +0.25 stop for a dim golden hour or overcast day, never at night, adapting over ~1.5 s, snapped on
teleports and A/B stills. The scripted version is deterministic, costs nothing, and can be matched to references by
editing numbers. Bloom (pause point 3) is not touched yet. The benchmark gains A/B stills (`--bench-compare`), so the
two models are compared on identical frames.

## D82 — Light model 1 tuned to Tom's references (2026-10-12)
Tom's nine references (six Valheim screenshots, three painted skies; `docs/ATMOSPHERE_2_0_REFERENCES.md`) were
measured region by region. They disagree with model 1's first guess in one clear way: the shade is **teal-cyan**
(hue 185–200), not violet-blue; dusk is lavender to pink-violet; night is deep saturated teal; the haze glows warm
toward the sun. Model 1 now uses those hues (shade fill, a bigger fill share at night, haze colour by phase, fog sun
scatter 0.42 at a low sun → 0.2 at noon, night haze `0d2a36`). Build 47's model is untouched. Bloom, rays, clouds and
distance haze from the same references are assigned to pause point 3, M2, M3 and M4.

## D83 — Light by biome, time and weather: light profiles (2026-10-12)
Tom: "colors depend on the biome the player will be in, the time of day, weather — that was just an example." So light
model 1 has no global palette: `Content/light_profiles.json` holds five profiles (temperate forest, plains, taiga and
cold lands, desert and dry rock, swamp and wet lowland; every one of the 18 biomes is assigned, unlisted ones use
temperate). Each profile: shade-fill and haze curves over the sun elevation, night haze, overcast and storm colours,
sun tint, fill share by day and night, sun scatter and an exposure bias. The profiles of the biomes at the player are
blended by weight, drifting over ~3 s (snapped on teleports and A/B stills); overcast and storm move each profile
toward its own overcast/storm colours. The temperate profile carries D82's values, so the references still hold
there; the others are first proposals to be judged in captures. Tuning is editing the JSON, not code.

## D84 — Light model 1 nights: dark but readable; captures wait 30 frames (2026-10-12)
A/B night captures: build 47's night forest is near black (mean ~3/255), model 1 only slightly lighter. Tom's night
reference is dark but readable (silhouettes against teal mist, a moon halo). Model 1: moonlight ×1.5, sky light at night
0.16 → 0.2, up to +¼ stop of night exposure (on top of the forest lift; cap ×1.5). Build 47's model unchanged. The
benchmark now waits at least 30 frames before measuring: the sky's radiance map follows a jump in the time of day over
several frames, and on a slow machine the 3 s warm-up was one frame (the first night still was lit by the noon sky).

## D85 — M2 forest rays shoot-out: two candidates behind *Forest rays* (2026-10-12)
The approval asked to compare both forest-ray approaches before choosing. Setting `fx.forest_rays`: *build 47*
(default, unchanged), **A — volumetric forest air**: a thin 3D-noise haze under the crowns in a 160 m box around the
camera (`ForestAir.gdshader`, a FogVolume), lit by Godot's volumetric fog through the sun's shadow map, so the shafts
are real (they come through actual gaps, also with the sun off screen), with the sun's light into the fog raised up to
2.8× in a closed forest; costs the volumetric fog pass. **B — screen-space shafts**: the existing radial shafts, up to
2.5× inside a closed forest (on there even when *Sun shafts* is 0); cheap, but only with the sun on screen. Both follow
the canopy around the player (none when flying above it), the sun's height (none at night) and storms. Captures:
suite `rays` (forest shafts facing the sun, forest walk, forest noon; every still in all three modes). Tom chooses.

## D86 — Tree detail hand-over dithered in the shaders; no stale weather map (2026-10-12)
Tom's dump 104752: a grey-blue band at eye height across tree crowns. Cause: the detailed → lighter tree model
hand-over (at *Full-detail trees*, 80 m there) used Godot's visibility-range fade *Self*, which draws a fading object
in the transparent pass — out of the depth buffer the full-screen effects read. The distant rain (a full-screen pass
that only draws beyond 1.5 km) saw those crown pixels as open air and painted its haze over them; it was on although
the weather was off, because switching the weather off left the last weather map active. Fixes: the hand-over now
uses the same per-pixel ordered dither as the 3D tree → impostor hand-over (`TreeFade.gdshaderinc`, global `tree_lod`,
per-MultiMesh `tree_lod_role`; canopy, bark and placeholder-plant shaders), so the trees stay opaque and in the depth
buffer; with the weather off the weather and wind maps are disabled. Grass and scatter still use Godot's fade at their
own distance limit (near the ground, below the horizon; noted).

## D87 — Cloud seams wait for M3 (2026-10-12)
Tom and Noor agree: the remaining cloud artefacts (quality *volumetric*: mountains cut their silhouettes out of
clouds; *volumetric v2*: a flat, hard-edged patch where clouds in front of far land meet the sky's clouds) are not
patched further in the current renderer. M3 replaces the cloud model with one cloud pass drawn in front of and behind
the land alike, and these two shots (dumps 115949 / 120402, Tom's office PC) become its acceptance captures.

## D88 — Lake waves fade in the shallows; weather off resets the wind (2026-10-12)
Tom's dumps 131735 / 131752 / 131957: water standing metres above flooded lake margins, with walls where it met a
river. Water experimental 3/4 give lakes fetch-limited FFT chop that grows with the sea state, but, unlike the sea's,
with no shallow-water fade: in 0.3–2 m of water a big lake carried full storm waves. They now fade between 0.15 and 3 m
of depth (verified on dump 131752's spot: a calm, clear margin; the deep lake keeps its waves). The gale itself was
Tom's *Wind strength* at 4 (the maximum: the classic wind's 5–10 m/s × 4, with the weather off); not a bug. Turning the
weather off now also hands the wind explicitly back to the classic model (the early return left the last simulated
steering in place).

## D89 — Terrain revision 15: lake outlets keep the lake's level inside the lake (2026-10-12)
Tom: "holes in lakes … like a crater in water, steep walls of water". `--probe-water` (new developer tool) showed it on
every lake of his world: `RefineSurfaces` started each lake's outlet river at the lake level and then let it follow
the ground along its course, which inside the lake is the lake bed — all 15 outlets ran 3–113 m below their lake's
surface, a trench of water across the lake (a crater where a short stretch lies inside). Revision 15: the outlet keeps
the lake's level while its course is inside the lake (within 1.6 cells, as the lake's own reach); and in the sampler a
river point inside a lake reach, under the lake surface and below the lake's level, is lake water (outlets that leave
and re-enter). After: no trench in any lake; at the outlet most lakes step down 0–4 m, three by 8–114 m (perched lakes:
physically waterfalls, drawn as a steep sheet for now). *Terrain version* gains **Build 51** (revision 14) as the return
point; its fingerprints are frozen (`terrain-build51.json`, with the build 51 biome catalogue), the current ones
re-recorded.

## D90 — Water tool sizes and slow rain erosion (2026-10-12)
Tom: bigger water tools, and "streams that form during rain could erode the ground — REALLY SLOWLY so the whole world
won't turn into river world on day 2". **Water size** (`,` smaller · `.` bigger, 1–4): G pours 2.5 → 160 m³/s spread over
a disc up to 8 m across (not a column on one cell); J springs give 0.6 → 38 m³/s over the same disc. **Rain erosion**
(setting *Rain erosion*, default 1, 0 = off): a sediment model in the local water simulation — flowing water picks up soil
where it can carry more than it holds (capacity ∝ depth × speed²), drops it where it slows (pools, the foot of a slope,
when the water dries up), carries it with the flow, and loses it into rivers, lakes and the sea. At 1 the bed is cut by
at most 3.6 cm an hour even under a creek-sized stream (rain runoff is far less), so gullies need many storms. Every
10 s, once some cell has changed by 4 mm, the change goes into the terrain edits (as digging: the 1 m vertex takes the
mean of its four 0.5 m cells) and the touched tiles are rebuilt; the simulation's own floor already carries it. Test:
off changes nothing; on, a 0.6 m³/s stream for 10 min cuts 0.6 cm at most, and worn = settled + carried off + in the
water.

## D91 — Terrain revision 16: no sea pockets inside lakes (2026-10-12)
Tom (dump 182351, the benchmark lake): still a crater in a lake — inside it the sea, around it walls of lake water.
`--probe-water` showed a different cause from D89: the lake (level 13 m) lies near the coast, and the coastline's
fractal wiggle cut a small patch of "sea" (land ≤ 0) out of its basin; the sampler returns sea for such points before it
looks for lakes, so the water surface dropped from 13 m to 0 m over a bed at −2.1 m. Revision 16: a sea point inside a
lake's reach (within 1.6 cells, as the lake fill) with its bed below the lake surface is part of the lake. Test: Tom's
world rebuilt from the dump parameters (his spot is now lake at 13 m), and rings of probes around every lake of four
worlds — sea inside a lake: 2 before, 0 now. The preset worlds' fingerprints did not change (none had a pocket).
*Terrain version* gains **Build 52** (revision 15); its fingerprints are frozen (`terrain-build52.json`). Also fixed:
*Terrain version* stopped at index 4, so **Build 51** could not be chosen (it fell back to Build 5).

## D92 — Forest rays: candidate A (2026-10-12)
Tom compared the rays suite (build 52): "both are good, but A looks a little bit better". Cost on his RTX 3080 is the
same within ~1 fps (57 fps over the forest scenes either way). M2 goes on with **A** (volumetric forest air lit through
the canopy's shadow map). B (screen-space shafts) stays selectable until M2 is finished, then becomes a fallback for
weaker GPUs if it is still useful. The defaults do not change while Atmosphere 2.0 is experimental. His remaining note,
"an issue with mountains in the background", is taken as the cloud/mountain seam of D87 (M3) unless a dump says other.

## D93 — Tree hand-over role in the instance data, not an instance uniform (2026-10-12)
First GPU runs on Tom's PC (dump 182351, his settings): ~1,020 Godot errors per run, "Too many instances using
shader instance variables"; in the benchmark forest ~1,200–1,360; with *Trees* 3 / *Far trees* 4, 15,710. D86's
`tree_lod_role` was an `instance uniform`, and Godot gives every instance of such a shader 16 slots of the global
shader buffer (65,536 slots: ~4,000 instances), set or not, so the canopy, bark and placeholder-plant batches and also
every impostor and far-tree batch (whose shaders never read it) took slots. Batches past the limit got none and lost
the detailed → lighter dither. Raising the buffer 4× still overflowed at the heavier settings, so the role now travels
in each 3D tree instance's custom data (`INSTANCE_CUSTOM.x`, 16 floats an instance instead of 12) and reaches the
fragment as a flat varying; the impostor and far-tree shaders define `TREE_NO_LOD_ROLE`. The simplified-shadow twin,
which shared the lighter model's MultiMesh but needs role 1, gets its own copy of the buffer (near cells only).
Result: no errors at either setting; the benchmark forest matches `main` within run-to-run noise (only swaying grass
differs). A fix, no switch (as D86).

## D94 — Why the clouds look weak; *Cloud look* proposal (2026-10-12)
Tom: the clouds look weak (low contrast, little detail, smeared); find the cause before changing anything. Tested on
dump 182351 (400 m up, cumulus forced, 15:00 north and west), one variant at a time against build 53:
* **(a) Wind strength 1 instead of 4**: crisper, lumpier edges and fewer streaks (+3–13 % contrast, +7–8 % detail).
  `wind.y` = speed / 8 and the detail streaking ramps 0.5 → 1.6, so Tom's *Wind strength* 4 (~13 m/s) streaked every
  cloud fully and lowered the clouds' density (softer edges). A real, moderate cause.
* **(b) Godot's fog off for clouds only** (test: CloudsNear draws every cloud, from a twin with `fog_disabled`): by far
  the largest change — bright, clear clouds instead of grey-pink ones. Found while testing it: **Godot fogs the sky's
  half-resolution pass as well as its full pass** (`sky.glsl` skips fog only in cubemap passes; Godot 4.7.2 source), so
  the sky's clouds took the depth fog's sky affect and the volumetric fog twice, and its in-scatter was added even where
  there is no cloud. Clouds in front of the land (CloudsNear) are fogged once: with volumetric fog on, a seam of ~49/765
  across a cloud (split test), ~10 with it off. (The cloud session's split test had no volumetric fog veil.)
* **(c) Cloud aerial perspective halved**: no visible change (±1 %): at 5–15 km it is 0.1–0.3. Not a cause.
* **(d) Stronger self-shadowing**: darker bases, a little more relief (+5–27 % contrast). Helps, but the references'
  bases are light blue-grey (#aeb6c8), not dark.
* Also ruled out: the sky's half resolution (fog off, half vs full resolution: same detail).
**Proposal: setting *Sky → Cloud look*** — *build 53* (default, unchanged; verified identical) or *reference*:
(1) the double fog undone: Godot's fog is x·A + B per pixel; the half-resolution pass writes the clouds × 2048 (B becomes
negligible), a new quarter-resolution pass writes 2048 alone (≈ A × 2048), the full pass divides — the clouds are fogged
once, like the rest of the sky and like CloudsNear (seam 49 → 9); (2) wind streaks from ~12 m/s, full at ~20 m/s;
(3) crisper cauliflower edges (denser, deeper erosion, billows down to a flat base); (4) bases lit blue-grey by the sky
by day (golden hour as before), tops near-neutral with the sun high, a little more self-shadow. Cost: none measurable
(86 vs 91 fps). Artistic: Tom picks; defaults unchanged. Test switches kept for later tuning: `--cloud-split-test=4`,
`--cloud-fog-off`, `--cloud-dev=x,y`.

## D95 — Tom's first play of the reference clouds: tree hole, horizon line, far land (2026-10-12)
Tom played the source build with *Cloud look: reference* ("clouds look good with these settings") and sent dumps
220450–222024. Fixed (technical), each checked on his dumps in an isolated user folder:
* **A hole in the forest under the camera** (dumps 220524, 221042: from 120–155 m up, bare ground in a ring around a
  square of trees). A regression shown by D93, not made by it: Godot switches each tree batch by the **3D** distance to
  its box's centre (`_visibility_range_check`, 4.7.2 source), while D86's dither measured the **horizontal** distance
  per pixel; from above, the detailed batches went off while the lighter ones still left the band to them. Before D93
  most lighter batches had lost their role to the instance-uniform overflow and drew in full, hiding it (commit 5c45cda
  renders the dump whole). Now the dither measures 3D, and the two models' ranges are padded by a cell's half 3D
  diagonal (~95 m) so both are on wherever the dither needs them. The ground forest matches `main` (difference 0.5,
  run noise 0.1); cost in the densest forest at *Full-detail trees* 130 m: 60 → 56 fps. The simplified-shadow twin is
  not padded (+40 % of that cost for little): its shadows end by cell as in builds 51–53. A free alternative (switch
  whole cells, a visible cell edge between the two models at 60–110 m) is kept in reserve.
* **A stepped line along the horizon inside clouds** (dumps 220450, 221259, 221314): water writes no depth, and beyond
  the farthest seabed the far sea reads as sky — CloudsNear left those pixels to the sky, whose clouds are drawn behind
  everything, and the sea was then drawn over them: a strip of clear sea. With *Cloud look: reference*, CloudsNear draws
  every pixel below the horizon, sky ones included, and the sky's composite leaves them (both now match: D94). *Build 53*
  unchanged.
* **Horizon land cut at 90 km**: the camera's far plane was 90 km whatever *Horizon land* said (~100 / ~250 km). The far
  plane now follows the horizon land, which also reaches at least the true horizon for the camera's height (+10 %, in
  25 km steps, at most 400 km: ~160 km from 2 km up).
Explained, not changed (Tom decides): the see-through cap on a summit (dumps 222017 / 222024) — the cap wraps the summit,
so a ray toward the slope crosses only the thin layer of cloud in front of the rock; the near pass's step budget is not
the cause (128 vs 512 steps: identical); caps are not dense enough to hide what is inside them. The repeating pattern
from 20 km up (dump 221223): the tileable cloud map, dozens of periods in view (M3). The lens disk: open item (HANDOFF 2).
Wish: turbulence inside clouds. Test tools: `--cloud-dev=x,y,z` (z: CloudsNear step budget).

## D96 — *Cloud look: reference* is the default (2026-10-12)
Tom, after playing it: "keep the clouds because they are the best so far, but make a snapshot … so that we can go back".
Return point first: branch `pre-cloud-look-reference` and tag `return-pre-cloud-look-reference` = `72b98d9` (D95, with
*Cloud look* defaulting to *build 53*); in game *Sky → Cloud look → build 53* keeps the old clouds. Then the default
became *reference* (a fresh install renders as an explicit *reference*: difference 1.0, run noise 2.8; *build 53*: 17).
Players' saved settings keep their own choice. Benchmark profiles do not pin the setting: captures from here on use
the new clouds (compare older captures with `--set=sky.cloud_look=0`). Also tagged `handoff-2026-10-12` (= `67771ba`),
which the handoff asked to create on the PC.

## D97 — Open cloud choices as switchable drafts (2026-10-12)
Tom: "start working on the open choices". Each is a setting next to the current look, default unchanged, for his pick:
*Sky → Cloud caps* (build 54 / dense: the cloud mountains catch up to 3.5× denser, so a cap hides its summit — works on
dumps 222017 / 222024), *Sky → Cloud turbulence* (off / on: churning eddies ~60 m across within ~600 m of the camera —
draft: not yet visible in the stills, needs a test inside a cloud), *Sky → Lens clouds* (build 54 / stacked: smaller,
thinner plates with wandering rims and a second lens downwind — draft: from below the thin plates read as hard blades,
worse than the disk; to be reworked). Dumps now carry `--cloud-drift`, so cloud scenes rebuild exactly.

## D98 — Alden's torch (R) and first person (2026-10-12)
Tom: "nights are looking really nice … can we give Alden a torch? Nice and flickering on the wind, with a little bit of
smoke" and "zooming in to the maximum, could it go into first-person mode?". **Torch** (`Torch.cs`, R lights / puts it
out, `--torch` for shots, dumps record it): a stick with a glowing wrap; a flame of 72 small additive particles living in
the world (it trails behind when walking) that leans and streams downwind with the gusts; thin smoke drifting off with
the wind, unshaded (warm just above the flame, then dim grey: lit by the torch it burned to white balls); a warm omni
light (16 m, shadows) whose brightness breathes and licks and whose position trembles a few cm, so the shadows move.
Held in the right hand, the arm raised and the torch tilted away from the head. Particle billboards need
`billboard_keep_scale` (without it every particle was 1 m wide: a white ball). **First person**: one wheel step in from
the closest zoom; the camera at the eyes, the body faces where you look and stays as a shadow (its meshes shadow-only),
the torch at the lower right of the view; one step out returns. Not yet in a build.

## D99 — Gameplay direction: building blocks, sandbox settings, PZ survival (2026-10-13)
Planned with Tom in conversation, no code: `docs/GAMEPLAY_DESIGN.md`. Project Zomboid survival; tools and opportunities,
never goals ("as many game mechanics as possible that will allow them to live in the world of Thornwake as they
want"); every rule a sandbox setting with presets; expandable, so professions are not systems but emerge from a few
generic blocks (tagged items, one action/recipe pipeline, stations, skills by use, needs, one effects system, world
changes keyed by position, creatures, trade and reputation, written knowledge) with the content as data. Decided:
traits but no occupations; on death the gear drops at the body and skills carry over only through journals the player
chose to write (automatic share as a setting); books written by people of Thornwake are the tutorial; regrowth,
spoilage, wear with lossy repair, quality from the crafter; alchemy from ingredient properties; magic open to everyone,
spells built from parts, mana plus reagents, acting on the world's simulations; combat like Valheim / Conan /
Soulmask; climbing (important); Valheim-style sailing on the real wind and waves. Replaces the step order of
`GAMEPLAY_PLAN.md`; first slice: chop → campfire → cook a fish → survive a cold, rainy night, with a first book.

## D100 — Order of gameplay work; carts and draft animals separate (2026-10-13)
Tom agreed the order in `docs/GAMEPLAY_DESIGN.md` §14: (0) a small multiplayer spike first — two players, shared seed,
time and weather, one shared world change — so every mechanic is built multiplayer-ready instead of rewritten later;
(1) proof-of-concept mechanics as placeholders (needs, inventory, actions, chopping, campfire, fishing, cooking, a
placeholder animal, a raft or boat); (2) a real multiplayer test with 4–12 players; (3) settlement sites and roads with
placeholders; (4) the living world (economy, caravans, bandits, events). Atmosphere 2.0 continues in parallel. Carts
and draft animals are separate (an animal is a creature with an owner: it can be led, ridden, sold or stolen); hand
carts first, animals later.

## D101 — Multiplayer spike, first shape: host and join (2026-10-13)
`docs/GAMEPLAY_DESIGN.md` §14.0, branch `multiplayer-spike`. **Transport**: Godot's ENet with raw byte messages
(`SceneMultiplayer.SendBytes`, no RPCs on node paths), so the messages (`Net/NetMessages.cs`) are plain binary with no
Godot types; channel 0 reliable (welcome, edits, settings, digs), channel 1 unreliable (positions, clock). **Server and
client parts apart**: `NetServer` holds the true state (players, their states, the edits it sends) and checks what
clients send (version, a sane brush, digging near where the player stands); it reaches the world only through
`IWorldHost` (world arguments, world settings, clock, edits, apply a dig) — the host's WorldLab implements it now, a
headless dedicated server later. `NetClient` applies what the host sends through `IClientGame`. The host runs both; its
own player reaches the server part without the network (peer 1). **The player split**: `Character` (body, walk,
torch, first-person hiding) out of WorldLab; the local player's movement, camera and tools stay in WorldLab (one local
player per PC), remote players are `RemotePlayer`s (a Character and a name, drawn 100 ms behind and interpolated,
extrapolated ≤ 0.25 s). **What is synchronised**: on joining the world (WorldLab's own world arguments — preset, seed,
every generation parameter — plus a custom world type's JSON), the world-affecting settings (`time.*`, `sim.*` except
volume, cloud cover, wind strength, sea state; graphics stay one's own; applied as overrides that are never saved over
the player's own and are restored on leaving), the clock (day and phase; joining snaps, then once a second the gap
closes over ~2 s), the waves' clock, the gusts' clock and the clouds' drift (all accumulated per PC, so they come from
the host), positions ~20 a second, terrain edits as whole 32 m chunks (changed ones ~20 a second, all of them to a late
joiner). A client's dig is a request (the tool's resolved brush) the host applies and answers with the volume (the soil
bag); the hole reaches everyone as chunks. A client runs no rain erosion (only the host changes the ground). **Start**:
`--host[=port]` (UDP 7777), `--join=address[:port]`, `--name=`, `--window-at=x,y`; `TEST_MP_HOST.cmd` and
`TEST_MP_JOIN.cmd` open two windows side by side. Verified on this PC: the client got the welcome (1.7 KB), built the
same world, appeared beside the host and showed them. Not shared yet: local water (as agreed), the simulated weather's
own state (to verify).

## D102 — Multiplayer: join screen, network log, no player limit, digs verified (2026-10-13)
Tom confirmed checkpoint 1 (two windows see each other move) and asked, before an internet test with a friend in
France, for more players, a join screen and network diagnostics. **Player limit**: none in the code; ENet accepts up to
32 connections; the real limits are the host's upload (positions: ~1 KB/s per player in, the host sends everyone's to
everyone — ~1.9 Mbit/s for 16 players) and its CPU (§14.1); left as it is (Tom). **Join screen**: the launcher's
*Multiplayer…* page — name, UDP port, *Host a game*, the host's address (IP or name, `:port` optional), *Join*;
remembered in `user://multiplayer.cfg` (`Net/NetLaunch.cs`); the joining screen shows the connection's state and why it
failed. **The host changes world** (Esc → new world): everyone builds the new world and comes back beside the host
(message `World`; protocol 2). **Network log** (`Net/NetStats.cs`): while a session runs, one line a second to
`user://debug/net-<time>-<role>.log` — every peer's round trip, jitter and loss, bytes and messages by kind in and out,
the clock's offset to the host, how regularly positions arrive and how often a player was drawn guessed ahead, chunks
received — and every event (connected, welcome, joined, left, refused, world changed, digs applied or refused) with its
time; F9 dumps add a summary, the latest events and the log's path. First reading (two windows on one PC): round trip
40–90 ms (ENet is serviced once a frame in each game), positions every 60–80 ms → the send timers now keep their
remainder (20 a second on average). **Digging (checkpoint 2)**: a test (`--net-dig`, `--net-probe`) found a client's dig
dropped when it arrived before the client's first position (reliable and unreliable messages travel separately); now
accepted, and every dig decision is logged. Verified: the host's trench reaches a player joining 15 s later, the
client's dig is applied by the host (5.6 m³) and both read the same ground height after it (19.327 m).

## D103 — Multiplayer: the weather needs no syncing; Tom's router checked (2026-10-13)
§14.0 done-criterion 3 (same time, weather and clouds). `WeatherField` is deterministic in seed, position and game
hours (nothing stepped; storm cells carry ids shared by everyone), and the clock is the host's, so the weather follows
by itself; the local easing toward it converges. Measured with `--net-probe` (simulated weather on, day 3, 15:00):
host and client both cloud cover 0.586, no rain, no storm, wind from the west 0.984 / 0.985 (they stand 3 m apart);
gusts differ only between moments sampled at different times (their clock is synced once a second). Nothing more is
sent. Tom's network (for checkpoint 3): public address 83.175.178.135; the route's first hop after the router is a
public address (84.116.254.65), so most likely no CGNAT; the router does not answer UPnP (off), so port 7777 must be
forwarded by hand (steps in PLAYTEST_REWRITE.md, build 55). A later option: open the port by UPnP when hosting.

## D104 — Tom's line is DS-Lite: hosting over IPv6 (correction to D103) (2026-10-13)
The first internet test failed: the friend's client tried for 36 s and got no answer; Tom's host log for the same session
shows nothing arrived. The router page (UPC/Play Connect Box, CH7465PLAY) says **IPv6 DS-Lite: Enabled** (aftr01.play.pl):
the router has no IPv4 internet address of its own; 83.175.178.135 is the provider's shared gateway, so IPv4 port
forwarding cannot work. D103's "most likely no CGNAT" was wrong — the traceroute's first public hop was the DS-Lite
gateway itself. Ways ahead for Tom, in order: (1) **IPv6** — the PC has a stable global address, the game's host already
listens on IPv6 (tested over ::1) and the join screen takes IPv6 addresses (bare in build 55, also `[addr]:port` since
9b0ea58); needs the friend to have IPv6 and UDP 7777 allowed in the router's IPv6 firewall and Windows Firewall;
(2) the friend hosts if their line has its own IPv4; (3) a tunnel (playit.gg handles UDP); (4) ask the provider for a
public IPv4 (no DS-Lite). For a later build: say on the Multiplayer page that DS-Lite / CGNAT lines must host over IPv6
or a tunnel, and show the host's own IPv6 address there to copy.

## D105 — First internet test: Poland ↔ Brazil through playit.gg (2026-10-13)
§14.0 done-criterion 4 (a friend over the internet, ping and bandwidth measured). Tom hosted build 55 on his DS-Lite line
(D104) through a playit.gg UDP tunnel (free plan; only the host runs the playit program; the game server still runs on
Tom's PC, playit only relays); the friend (TeaBeca, Telefônica Brazil, IPv4 only) joined `cairo-teal.tun.ply.gg:49088`.
The friend's earlier "no answer" was a timing miss (Brazil is 5 h behind; the attempt came 15 s after Tom's host closed).
Two sessions, 20 min and 4 min (host logs net-…-184317 / -191708): round trip **~320 ms** (10–90 %: 310–330 ms, jitter
~11 ms, spikes to 1.1 s), loss 0.2–0.5 % (bursts to 10 %), the host's upload **~1.9 KB/s** with one guest (bursts of
100–120 KB/s when edit chunks go out), the guest's positions every 50 ms as designed, 100+ of the guest's digs applied
(shovel and the terraform tool). Found: (1) the join screen lost the port of `address:port` (fixed, 8c7bd27); (2) a 48 s
gap in the guest's positions while their terrain loaded after a 20 km jump (no state is sent while `_holding`) — send
positions while loading too; (3) DS-Lite / CGNAT lines need a relay: later Steam networking or our own relay, and the
Multiplayer page should explain it. Waiting for the guest's own log (clock offset, how often the host was drawn ahead)
and how it felt.

## D106 — The host's freezes after teleports were rain erosion; rain shared; join fixes (2026-10-13)
Tom's host froze for 12 s and 48 s (and once for good) after map jumps in the internet test, with rain started by H.
Both logs line up (the friend's clock is 407 s behind in session time): each freeze ends with one Chunks message of 24–28
edit chunks (98–122 KB) from the host, and the friend's side shows the host silent while they kept sending. Cause: rain
erosion (every 10 s, host only) hands over the worn cells of the local water window **and** of the window just left;
`ApplyErosion` changed one rectangle over all of them, so after a jump it walked every 1 m vertex between the old and
new place (366 × 92 km in the reproduction: 33 billion vertices, the game hung) and invalidated every tile in between.
My earlier reproductions had no rain. Now `TerrainEdits.Add` changes only the vertices given, chunk by chunk, and only
the touched chunks are rebuilt; the ground comes out identical (same values as `Modify`, test *erosion far apart*).
Reproduced and checked with `--rain --teleport-test=6,35` (old: hung at the first jump; new: no hitch over 500 ms
from erosion). `--rain` now starts the rain outside captures too, as the dump's Reproduce line meant.
Correction to D105 (2): the 48 s gap in the guest's positions was this freeze of the host, not the guest loading.
Also: rain switched on with H on the host is now part of the clock message and rains for everyone (protocol 3);
on a joined game H only says the host decides. From the friend's logs: a failed join (the address with two ports)
crashed in `StepJoining` because the client part was made after the connection; it is now made first. After a drop
the game kept sending positions to a closed connection (thousands of errors per minute in the log); nothing is sent
now unless connected.
Tom's requests from the same session: the world map's marker is now an arrow with a notch at the back (the "▲"
triangle did not show which way it pointed); the other players are on it as arrows in their tunic colour with their
names, moving while the map is open, and a *Players* list beside the map goes to them (beside them, on the ground: the
"teleport to another player" menu). To set a game up before hosting: Esc → *Host this world…* opens the world already
here (made and dug alone first) on the port and name from the launcher's Multiplayer page; *Host a game* in the
launcher still starts hosting at once. The custom world type sent to joiners is now the one the world was built from
(it was whatever the menu's list showed). Diagnostics kept: frames over 500 ms are logged as HITCH with the slow steps
(and into the network log), the log is flushed on every line (a crash keeps it), `--teleport-test=count,seconds`,
`--net-dig-repeat=seconds,radius,strength`, `--host-here=seconds[,port]`, `--map-shot=png,seconds`.

## D107 — Storm: no sun dog and less sun glow through the deck (2026-10-13)
Tom's dump 204727 (storm, 12:23, sun 30° up, Atmosphere 2.0 light model, volumetric v2 clouds): "during the storm …
I can still see the sun glow". Two things, found by switching parts off one at a time and measuring the sky's
brightness on the sun's side against the other side (167 vs 109 in the reproduction):
1. **A sun dog** (the coloured spot of the 22° halo) shone through the storm deck: the sky shader adds the halo after
   compositing every cloud layer, dimmed only by the eased storm value (0.34 there). The halo forms in the cirrus, so
   now it is also hidden by every cloud in front of the cirrus (`clear`, tracked with the sun disc's dimming).
2. **The broad glow** came mostly from the volumetric fog: Godot lights it through the shadow map, which the clouds
   are not in, so under a full deck it went on scattering full sunlight forward, toward the hidden sun. Its sun energy
   now dims with the cloud cover (`gloom`, the value that already halves the sunlight under an overcast): × (1 − 0.9 ×
   gloom), 0.37 under a full deck. Sun side 167 → 145, the other side 109 → 106. A clear or broken sky (gloom 0) is
   unchanged. Not the cause (no change when switched off): the storm deck's sun-side glow, the sun glare, the storm
   overlay's 5 % leak, the deep-cloud forward light in the cloud march. What is left is the deck's own structure (thinner
   toward the storm's edge). Return point: build 56 (`404a9c5`).

## D108 — Step 1 starts: felled trees as a world change (2026-10-13)
§14 step 1 (placeholder mechanics) begins with §15's first slice. A generated tree's identity is its lattice cell
(Vegetation's 7 m lattice from the seed; the cell size follows the world's forest density, a world setting, so it is the
same on every PC). `ObjectRemovals` (Game/WorldGen, beside `TerrainEdits`: generic, no gameplay in WorldGen) holds the
cells taken out, with the game time, and the keys changed for the host to send — a felled tree reaches late joiners
like dug ground does, and the time stamp is there for regrowth (§6). `Vegetation.Trees` leaves removed cells out, so
the tree field, impostors and the level-0 collision all lose the tree once the tiles around are invalidated.
`TreeAt` / `TreesNear` find the tree to chop. Trees come out bit-identical to before (a fingerprint of the trees around
two places, old vs new code; `--dump-tile` prints it). Next: the gameplay core (items, inventory, recipes, needs) as
engine-free code in `Game/Gameplay` with data in `Content/` (the original game's items.json / recipes.json are there
and are left alone: new files), then chopping, the campfire and the network messages.

## D109 — Darkness settings: overcast and storms, forests, nights (2026-10-13)
Tom: full overcast and storms should be darker; dense woods a little darker; and a sandbox setting for how dark nights
are, "without ruining how the sky and clouds look". Three settings, each at build 56's light by default (Tom picks the
defaults from the captures):
* *Overcast and storm darkness* (`fx.storm_darkness`, 0–1): under the deck (gloom) the sun's energy × (1 − 0.65 d),
  the sky light × (1 − 0.5 d), and the eye's lift under overcast (up to +¼ stop) shrinks to none. The clouds darken
  with the sun's energy (the sky shader lights them with it).
* *Forest darkness* (`fx.forest_darkness`, 0–1): the eye's lift under a closed canopy (up to +½ stop) shrinks to none
  and the sky light under the crowns × (1 − 0.35 f). Dense forest at noon: exposure ×1.50 → ×1.11.
* *Night darkness* (`sim.night_darkness`, Simulation page, so the host's applies to everyone): bright / normal / dark /
  very dark / pitch black = the sky light on the land at night × 1.8 / 1 / 0.5 / 0.25 / 0.06 and the moonlight the
  same. The exposure is not touched, so the sky, moon, stars and clouds look identical at every level (checked in the
  forest night captures). A torch matters at night now.
Defaults (Tom agreed with the proposal from the captures): storm 0.5, forest 0.5, night *normal*. 0 / normal brings
build 56's light back. Storms are to get more atmosphere later (Tom: "Storms have to be atmospheric, but we can work on
that later").

## D110 — Step 1's first slice playable: chop, campfire, needs, through the server part (2026-10-13)
* **Core** (`Game/Gameplay`, engine-free, headless tests `GameplayTests`): items with tags, an inventory, recipes as one
  pipeline (inputs, tools, a working station within reach, time, outputs or a placed object), placed objects (a
  campfire burns its fuel in game minutes), needs (food, body warmth, wetness, health; 0–100, per game hour) and
  `GameRules`, the host's rules for chop / make / fuel / eat. Content: `Content/gameplay_items.json`,
  `Content/gameplay_recipes.json` (new files; the original game's items.json / recipes.json are left alone). Start kit:
  a stone axe, three dried meats, *Notes on Felling* (Old Berta's line from §5).
* **Authority**: a player's PC asks (`Msg.Action`), the host's server part checks against where it knows the player
  to be (reach, tools, materials, a lit fire) and answers (`Result`); inventories go to their owners (`Inventory`),
  placed objects and felled trees to everyone (`Objects`, `Removals`) and all of them to late joiners in the welcome.
  The host's own player and **single player use the same path**: alone, a NetServer and NetClient talk without a
  network (Host this world swaps in the network's). Protocol 4.
* **Controls** (Tom): 6 holds the axe (1–5 put it away); the left mouse held on a tree in front of you (within 4.5 m,
  inside 60° of the view) chops it in 3 + 2.5 × size seconds with an arm swing others see (state flags Axe, Chopping);
  E puts the best wood in the pack on the nearest fire; I opens the pack (items, eat, make). Making takes the recipe's
  time and stops if you walk away; a campfire goes 1.8 m in front of you, lit, with 90 min of wood.
* **Felling**: the tree leaves the forest (tiles, tree field and collision rebuilt around it) and the original game's
  stump stands there; 1 + 2 × size logs and 3 + 3 × size branches.
* **Needs**: air temperature = the place's yearly mean (climate) + season (±3 °C in the tropics … ±10.5 °C at 50°) +
  hour (±4.5 °C, warmest at 15:00) − 3 °C in rain; feels-like = air + fire − wind chill − wetness. Food lasts ~2 game
  days. Freezing and starving hurt health; no death yet (health stops at 0 with a warning). Setting *Hunger and cold*
  (`sim.needs`, on; off for testing the world).
* Checked by `--gameplay-test` (alone and as a joined guest: chop, stump, tree gone, campfire built and drawn, fuel,
  eat, warmth) and a late joiner receiving the felled tree. Placeholders: the campfire's flames are the original
  game's static cones (a flickering light), the axe and stump its models; no saving yet (the rewrite has no saves).

## D111 — Chopping like Valheim: hits, a shaking tree, a fall, a log pile; torch and axe in their own hands (2026-10-13)
Tom (build 57): chopping should feel impactful, as in Valheim — the tree shakes, falls with physics, and turns into
logs; and the torch and the axe ended up in one hand, the torch in different hands in first and third person.
* **Hits, not a timer**: each axe stroke that lands (the swing's impact moment, ~1.4 a second) is one `Chop` action;
  the host counts them — a tree takes 3 + 4 × its size hits (≈ 6–8) — and sends every hit to everyone (`TreeHits`).
  Wood chips fly from the trunk at each impact.
* **Shake and fall**: on the first swing or hit the tree is drawn on its own (`TreeField.Proxy`: the detailed model's
  parts as one-instance batches, the forest's own meshes and materials) and left out of the forest's batches
  (`TerrainSampler.Hidden`, local, never sent). Each hit shakes its crown (a quick, dying sway). On the last hit the host
  picks the direction — away from the chopper, the wind pushing it (its share grows with the wind, up to 80 % at
  12 m/s: Old Berta's "the wind decides where a tree lands") — and every PC tips it over its base as a trunk pivoting
  under gravity (θ'' = 3g / 2L · sin θ, a nudge at the start), stopped by the ground ahead (higher ground: sooner), with
  a small bounce; it lies 2.5 s and sinks away.
* **Logs**: its wood then lies where the middle of the trunk came down as a **log pile** (a placed object with
  contents), picked up with **E** (Tom's gathering key) — the same for everyone and for late joiners. Valheim's next
  step (one big log you chop into pieces) is left for Tom to decide.
* **Hands**: the original model names its limbs from the viewer's side ("RightArm" is Alden's left). The torch is now
  always in his left hand, the axe in his right, and the first-person torch sits on the left too.
* Not done: the falling tree passes through other trees; the fallen trunk has no collision. Protocol 5. Checked by
  `--gameplay-test` alone and as a joined guest (20 checks: hits come back as shakes, the fall, the stump, the pile,
  picking it up, the campfire, eating).

## D112 — Felling in three acts: notch and fall side, impact, a physical trunk cut into logs (2026-10-13)
Tom (after build 58): a whole tree falling with physics looks stiff; in Valheim the tree becomes a bare log that rolls,
can be pushed, hurts, and is chopped into pieces — and felling should feel like an achievement and work, not deep or
difficult. Agreed plan: GAMEPLAY_DESIGN §5a (three acts; tree size sets effort and yield). Built:
* **Act 1**: the first hit sets the **notch** on the chopper's side (host: `_treeHits` keeps hits and the notch); a pale
  cut face grows on that side with the hits, then a back cut (placeholder geometry on the proxy); at two hits left it
  creaks ("It creaks…"), leans toward the notch and drops leaves; at 60 % the chopper is told to finish from behind.
* **Act 2**: the tree falls **toward the notch** (the wind up to half: 14 m/s and more), scripted as before; it hurts the
  player it comes down on (20 + 25 × size health, checked on each PC for its own player). On impact the crown **breaks
  up** (a burst of leaves and twigs, dust along the trunk, a camera shake nearby) and the proxy is gone.
* **Act 3**: the rules leave a **trunk** object (length 7.2 × size, radius 0.12 + 0.12 × size, the tree's species for
  its bark) and a **branch pile** where the crown came down. The trunk is a Godot RigidBody3D on the PC of its
  **owner** — who felled it, or who last walked into it (`Claim`; the host gives it over) — which reports where it is
  (`Move`, ~10 a second while it moves; `Moves` to everyone, unreliable); other PCs follow smoothly (a kinematic
  body). It rolls, can be pushed (walking into it), hurts when it rolls into you faster than 3 m/s, freezes when its
  owner is more than 150 m away (no ground collision there), and is let go when its owner leaves. The axe cuts it:
  two hits per cut, one cut fewer than its logs, each cut a pale ring on it; then it lies as a log pile (E).
* **Yield by size**: logs = the trunk's volume (π r² L) / 0.3 m³ (a size-0.8 birch 3, size 1.15 6, size 1.6 12),
  branches 3 + 3 × size; hits to fell 3 + 4 × size. Placeholders to tune.
* Code: the felling part moved to `WorldLab.Felling.cs` (dev-separable, as promised to Tom); protocol 6.
* Checked: headless (notch side, fall toward the notch, trunk owner, moves, claims, release, cuts, yield) and
  `--gameplay-test` alone (29 checks, among them: standing behind it is safe, pushed across it rolls 1.3 m, the host
  knows where it went) and as a joined guest (28).
* Not yet: the falling tree passes through other trees; the notch is a placeholder face, not a cut in the model;
  carrying weight (logs are heavy) waits for building (§5a). Tom will make tree assets by hand: a guide when he starts.

## D113 — E gathers: loose stones, berries, long grass; a fishing rod (2026-10-14)
Tom: E is for gathering — grass for plant fibre, berries, loose stones. Fishing (Enshrouded style, GAMEPLAY_DESIGN
§5b) needs a rod, the rod needs fibre: gathering first.
* **Identity**: loose stones (the 3.5 m lattice of `GroundCover.Rocks`, level 0) and berry bushes (the 9 m lattice of
  `GroundCover.Props`) are lattice cells like trees; `RockInstance.Cell` carries the cell (packed), `ObjectRemovals`
  gains layers **Stones** (picked up, for good) and **Berries** (picked: the bush is drawn without fruit, as a plain
  bush; the fruit is back after 48 game hours — the host's rules restore it). Generation is unchanged while nothing
  is taken (the same cells, the same chances; only a check of the removals added).
* **Finding them**: the streamer keeps, per drawn level-0 tile, its stones and fruiting bushes at their world places
  (`GatherablesNear`); E picks the nearest within reach. Order of E: wood lying in a pile, a campfire (fed), a berry
  bush, a loose stone, else **long grass** where you stand (land, the biome's grass > 0.3, not steep, not in water).
  Gathering takes a moment (stone 0.8 s, berries 1.5 s, grass 1.2 s); moving stops it.
* **Rules** (`GameRules.Forage`, action Forage, protocol 7): the host checks the reach (the cell's place from the seed)
  and that it was not taken already; whether one really grows there is the player's PC's word (it draws them).
  Stone ×1, berries ×4 (food 5 each, raw), plant fibre ×2.
* **Fishing rod** recipe: a branch and 4 plant fibre (6 s). Fishing itself next.
* Checked: headless (14 checks: reach, once only, regrowth after two days, berries as food, fibre, the rod) and
  `--gather-test` alone (7 checks) and as a joined guest (6; the host applied every gather).

## D114 — Fishing, a small Enshrouded-style version (2026-10-14)
GAMEPLAY_DESIGN §5b (Tom: fishing must be engaging, Enshrouded style for the final game). Step 1 builds a small
version of exactly that minigame, so it grows rather than being replaced:
* **Rod** (7; made from a branch and 4 plant fibre) with *strength* and *endurance* (item props); **bait** is required
  (berry bait: one berry → three baits; later worms from digging, better baits at a station).
* **Cast**: hold the left mouse button to throw farther (4–14 m where you look), release; the bobber must land in
  water. **Bite** after 4–14 s (×0.6 at dawn and dusk, ×1.3 at night, ×0.8 in light rain); the bobber goes under:
  click within 0.9 s, else it swims off. Moving reels in.
* **Fight** (`FishFight`, engine-free, tested): the fish pulls left or right (1–2.5 s), rests (0.4–0.9 s), pulls
  again; holding the other way (A / D) tires it (rod strength / its stamina in seconds); the wrong way or nothing wears
  the line (its pull × 0.2 a second / rod endurance); holding on while it rests wears it a little; a 0.2 s reaction
  window after each switch (perfect play loses no line; the test's hands, a quarter second late, still land a pike).
  Walking stops while reeling (A/D are the fish's).
* **Which fish**: by the water at the bobber (ocean, lake, river, pond) — trout and grayling in rivers, perch and pike
  in lakes, carp and tench in ponds, mackerel and cod at sea; pike and tench more at dawn and dusk. All land as raw
  fish for now (cooking at a fire exists).
* **Authority**: the fight runs on the player's PC; landing (or losing) one is the `Catch` action — the host checks a
  rod and bait, water near the player where that fish lives, not more than one catch per 0.02 game hours; the bait is
  used up either way (protocol 8). Others see the rod and the fishing pose (not the line yet).
* Checked: headless (216 checks: fish by water and hour, bite timing, perfect / slow / idle / wrong play, a stronger
  rod, the host's checks) and `--fish-test` (finds the nearest water, casts, strikes, fights, lands a grayling).

## D115 — Death drops the pack; a lean-to for a cold, rainy night (2026-10-14)
The first slice's end (GAMEPLAY_DESIGN §15: get through a cold, rainy night) and §4's death.
* **Death**: when health reaches 0 (cold, hunger, a falling tree, a rolling trunk) the player's PC asks `Die`; the host
  drops everything carried as a **pack** where they fell (E picks it up — the owner on a corpse run, or anyone else) and
  the player goes on as a new character with the start kit, at the world's start, fed and whole. Journals carrying
  skills over (§5) come with skills.
* **Lean-to** (3 logs, 8 branches, 4 plant fibre, 10 s): placed 1.8 m in front, open toward the builder; within 2.2 m of
  it the rain stays off and the wind drops to 30 %. Eight game hours of 2 °C rain and wind: out in it health falls;
  under a lean-to by a campfire it stays (tested). The needs line says "sheltered".
* Protocol 9.

## D116 — Saving the world (2026-10-14)
The rewrite saved nothing; the first slice needs it (a night survived should still be there tomorrow).
* **What**: `WorldSave` (Game/Gameplay, engine-free, tested): the world as its generation arguments (it is generated
  again from the seed — a save stays tiny: 906 bytes after a felled tree and a stone) plus every change — terrain edit
  chunks, generated objects taken out (trees, stones, berries, with their times), placed objects (fires, trunks, piles,
  lean-tos, packs) — the world-affecting settings (the world's rules), the clock, the clouds' drift, and players **by
  name** (ids change with every connection): every pack, and for the host's own player where they were and their needs
  (a joined player's needs live on their PC and come back fresh). A joined friend who comes back under the same name
  gets their pack back.
* **When**: Esc → *Save* (a time-stamped file), **F5** a quick save, an autosave every 10 minutes (alone or hosting; a
  joined player does not save). Esc → *Load…* lists the saves (newest first). Files: `%APPDATA%\Thornwake\saves`.
* **Loading**: the save's world rules are set, the world is built again (as a joining player builds the host's), then
  the changes are laid on, sent to everyone as changes (the host's own view included), the packs restored, the clock and
  the clouds set, the host's player put back. While hosting, everyone joined rebuilds the world with it.
* Not yet: a launcher *Continue* (proper menus later), several characters per world, the local water simulation's
  water (puddles are not kept).
* Checked: headless (10 checks: round trip, a fresh world with the changes, packs by name, a returning friend) and
  `--save-test` (fell a tree, pick a stone, save, walk away, load: tree, stump, trunk, stone, pack, place, time).

## D117 — Fishing as Tom plays it; the lean-to's roof the right way (2026-10-14)
Tom (build 60, dump 203051): the lean-to looked wrong; fishing should let him walk, the bobber should ride the water,
the fish should run left and right with the rod turned against it and bending, and high tension should show.
* **Lean-to**: its rafters and roof were mirrored (rising to the back); now the ridge pole on its posts is the high
  front edge and the roof slopes down to the ground behind (two signs).
* **Walking while fishing**: the bobber stays where it landed; the line (22 m) follows the rod; walk farther and it
  drags the bobber toward you along the water; dragged out of the water, it is reeled in. Only a click reels in (then
  cast again). With a fish on, **A/D turn the rod** (and Alden) against it instead of stepping sideways; W/S still walk.
* **The fight shows**: `FishFight` gains **Side** (where the fish has run, fast when unanswered, slowly when held) and
  **Tension** (0.1 resting … 0.45 answered … 1 unanswered, eased). The bobber is dragged up to 3 m left or right (kept in
  the water); the rod is a chain of five joints that **bends** toward the water with the tension and sideways toward
  the pull; the **line turns red** as the tension rises (and goes taut).
* **The bobber bobs** on its own (a few centimetres, a slow sway) on top of the drawn water surface (the sea's and
  lakes' waves): rivers and calm lakes have no waves to ride, which is why it stood still for Tom.
* Checked: headless (tension unanswered > 0.9, answered < 0.7) and `--fish-test` (pictures of the lean-to and a fight).

## D118 — Longer fish runs; a progress bar over the head (2026-10-14)
Tom: the fish should run farther left and right, at random; timed actions should show a small progress bar over the
player's head, with optional text.
* **Fish runs**: each run has its own length (×0.5 … ×3.5, mostly short, sometimes a long dash) and a fish that ran far
  one way tends to turn back; the bobber goes up to 7 m to either side (in the water).
* **Action bar** (`WorldLab.ActionBar.cs`): a small bar over Alden's head (in front of the view in first person) while
  he makes something, gathers, fells a tree (its hits so far), cuts up a trunk, charges a cast; the text ("Felling a
  birch", "Picking berries") can be switched off: *Interface → Action text*. Own player only for now (others' busy bars
  would need their action in the state flags).

## D119 — Pulled grass leaves a bare patch (2026-10-18)
Tom: the grass should disappear when harvested (stones already do: D113). `ObjectRemovals` gains the layer **Grass**
on a 1 m lattice; pulling long grass bares the 3 × 3 cells around the spot (for everyone, saved, sent to late joiners);
`GroundCover.LandFlora` leaves out the plant populations' tufts there (the same way it leaves dug ground bare) and the
tile is drawn again. Only bare cells: nothing left to pull ("No long grass left here"); a patch half-pulled gives one
fibre. It grows back after 72 game hours (the rules restore it, like berries). Checked: headless (the patch, nothing
twice, regrowth) and `--gather-test` (43 tufts in the patch before, 0 after).

## D120 — Hunting: animals, a spear, a bow, a sword, butchering (2026-10-18)
Tom: "implement hunting; for animals use the asset pack (ArtKit/AnimalsAssets.zip); basic weapons (sword, bow, spear,
arrows); simple butchering." §2's *Creatures* block, §9's first weapons; step 1's "placeholder animal to hunt".
* **Models**: the pack is Quaternius's *Ultimate Animated Animals* (CC0: free to use, no credit needed; credited anyway in
  `Assets/Animals/LICENSE.txt`), rigged with walk, gallop, eating, idle, attack, hit and death animations. Taken: **deer,
  stag, fox, wolf** (the wild ones); the horse, cow, bull, donkey, alpaca and dogs stay in the zip for the draft and farm
  animals of §12. Copied unchanged as `.gltf`; each is scaled at run time to its kind's height (`Content/gameplay_animals.json`).
* **The host simulates them** (§14.1: the host does everything first), ten steps a second (`Gameplay/Wildlife.cs`,
  engine-free, tested). Groups appear **out of sight** (90–170 m from every player) where the biome's tags suit them and
  go when nobody is within 280 m: the land keeps its animals, not each animal (they are not saved — cheap, and a
  reloaded world is not emptied by hunting). Each player is sent the animals within 230 m ten times a second (~30 bytes
  each, unreliable) and draws them 120 ms in the past, interpolated (`AnimalView.cs`), with the animation of their state.
* **Behaviour by temper**: *shy* (deer, fox) graze and wander, notice a hunter by **sight** (less at night) or
  **hearing** (a sprinter is heard twice as far, a still hunter half as far — so creeping up works), look up for a moment,
  then **flee, the whole group**; hurt, they run. *Proud* (stag): flees, but may **turn on a hunter who hurt it** close by
  (a kick, 22). *Predator* (wolf): packs of 2–4 hunt a player **at night or who comes close**, bite (12 every 1.3 s),
  **run when badly hurt**. Bites are the host's word, health is the player's PC's (a `Hurt` message; with *Hunger and
  cold* off nothing hurts). Flying players are not noticed. Sandbox setting **Simulation → Animals**: none / few /
  normal / many (§3).
* **Weapons** (items with `damage`, `reach`, `cooldown` props; Tom's controls of §9: what you hold decides the left
  mouse): **8 hunting spear** (34, reach 2.7 m: a thrust), **9 rough bow** (hold to draw — longer draws fly farther and
  hit harder, up to 40; release to shoot), **0 stone-edged sword** (27, quick cuts). The world has no metal yet, so the
  sword is a **hardwood blade edged with stone flakes** (a macuahuitl): a sword that fits the stone-tool start; an iron
  one comes with smithing. **The axe (6) strikes an animal in front of you** instead of a tree. **Arrows** (5 from 2
  branches, a stone or a bone, 2 fibre) fly **with gravity and a little drag** — they drop with distance (§9) — and
  others see them fly. The shooter's PC flies its own arrow and tells the host what it struck; the host checks the bow,
  an arrow in the pack (one is used either way), range (90 m) and pace; a miss can be **found again where it fell**
  (65 %, E), a hit may be **in the carcass** (50 %). Melee: the host checks reach (+1.2 m for the network's delay) and
  pace. Recipes: stone knife, spear, bow, arrows, bone arrows, sword, roast meat.
* **Butchering**: a fallen animal becomes a **carcass** (its model in the death pose; a placed object, saved). **E** with
  anything sharp (knife, axe, sword) butchers it — a few seconds (deer 7 s; a **knife** 40 % quicker) — into **raw meat**
  (cook at a fire: roast meat, 40 food), **hide** and **bone** (deer 4/1/2, stag 6/2/3, wolf 3/1/2, fox 1/1/0).
* **Not yet**: animals do not avoid trees or buildings (they walk through), no blood, no sounds, no tracks, no
  skinning or tanning steps, no PvP, others do not see your health. Values are placeholders to tune.
* Checked: headless (senses, herds fleeing together, reach and pace, kills, carcasses, butchering, the bow's damage and
  lost arrows, a wolf's bites, a hurt wolf running, spawning out of sight and none at *none*, leaving with the players, the
  network format) and `--hunt-test` in the game (a deer struck twice with the spear, its death animation, butchered; a
  stag shot through the camera's aim; a wolf's bite: health 100 → 64). Host + guest: the guest drew the host's four animals.

## D121 — Building: blueprints first, shapes by category, snapping (2026-10-18)
Tom: "basic shelter building (log foundation, log walls, log walls with window, stairs, roof from logs and/or thatch,
different shapes of tiles allowing detailed roofs); better placement of built objects (including the lean-to and the
campfire). First the player places a blueprint of the element of their choice, then adds the materials. Soulmask's
approach: build a wall, then decide it needs a window or a doorway — press a key and get the other shapes; categories of
objects. Snapping and rotation versatile: players build what they want from the available pieces. Use Blender if needed."
* **Pieces are data** (`Content/gameplay_pieces.json`, `Gameplay/Building.cs`): category, shape, material, cost, the
  box it fills, its **snap points**, the groups it may join (`attach`: a roof rests on walls and roofs, not on floors),
  whether it may stand on bare ground (with how far its legs reach down). 36 pieces in 7 categories: **Camp** (campfire,
  lean-to), **Foundation**, **Floor** (full, half: a stair opening), **Wall** (wall, window, doorway, half height; gables
  steep and low, peaks steep and low), **Door**, **Stairs** (a storey, 3 m over 4 m; steps, 1.5 m), **Roof** — slope,
  ridge, outer corner (hip), inner corner (valley), peak (pyramid cap) × steep (45°) and low (26.6°) × **logs or
  thatch** (20 roof pieces: square, hip, gabled, L-shaped roofs). Grid 3 m (the original game's and the ArtKit's), walls 3 m
  high so a steep roof's gable is one wall-sized triangle. Costs are placeholders (a wall 3 logs, a foundation 4…).
* **Controls (Soulmask style)**: **B** opens building: a bar of categories (**1–7**), the current one's shapes — **V**
  cycles them (Shift+V back), **X** the materials (roofs: logs / thatch); **R** turns 45°, the **wheel** 15° (Shift: 5°),
  **Page Up/Down** raise or lower (foundations on slopes), **Home** resets, **Ctrl** places without snapping; the **left
  mouse** places a **blueprint**, the **middle mouse** or **Backspace** takes the aimed piece down (all its materials
  back: building should invite trying things; a sandbox share later), **B / right mouse / Esc** closes. **E** on an aimed
  blueprint **brings materials** from the pack (as much as it still needs and you have; a second's work); a blueprint
  shows what it needs when you look at it, glows when aimed, and is not solid. **Aiming at the middle of a piece of the same
  category swaps it for the chosen shape** — its materials come back and go straight into the new one (Tom's wall →
  window wall), or **turns** it if it is the same shape; aiming at its edges snaps beside or on top of it.
* **Snapping** (engine-free, the host checks with the same code): the target is the snap point of a piece nearby
  closest to where you aim; the new piece is turned in quarter turns of that piece, and the pose chosen is the one that
  makes **the most of its points meet** others (a wall along a foundation's edge rather than across it; a roof's eave
  along a wall's top), with **its body toward where you aim** (a hip corner in the corner you point at, not half a cell
  along the wall), then **closest to the heading you want** (the camera's, plus your turns: R flips a roof between
  sloping inward and outward). No snap point within 2.2 m, or Ctrl: placed **freely** where you aim, at any angle. A piece
  may not overlap a piece of its own group (two walls in one place); a ground piece needs ground under it (or a joint),
  others a joint. Free-standing pieces stay up when what they rest on is taken down (no structural strength yet).
* **The campfire and the lean-to are pieces** (Tom: better placement): placed with the ghost (turned, anywhere in reach)
  instead of 1.8 m in front; the campfire is lit when finished; their recipes left the pack. **Finished roofs shelter**
  (rain off, wind ×0.3), like the lean-to; blueprints do not. **Doors** open and shut with E (the leaf swings, its
  collision with it). Finished pieces are solid (collision from their meshes); walking into a piece's edge up to 0.55 m
  steps up onto it (a foundation's deck) — only pieces, the terrain's own steps stay as they were.
* **Models**: `tools/build_gameplay_models.py` (Blender 5.1, `--background`) builds every piece and the weapons from
  simple shapes — stacked logs with their ends crossing at the corners, split-log decks and floors, log or layered thatch
  roofs, a plank door on a hinge — as GLBs in `Assets/Gameplay/` (34 pieces + 5 weapons, under 1 MB). Their materials are
  named (Bark, Wood, Thatch, Stone, Fibre) and get the game's own (a colour and a stretched noise grain:
  `GameplayModels.cs`). **Placeholders**: the shapes and sizes are the contract (§5e), the looks are for Tom to decide —
  any GLB can be replaced by a hand-made one of the same name, size and origin.
* **Network and saves**: placing, supplying, taking down and using are actions the host checks (reach 9 m); a placed
  object carries `Blueprint`, `Supplied` (what went into it), `State` (a door) and `Ref` (a carcass's animal): placed
  objects format 2, **save version 2** (version 1 saves still load: their campfires and lean-tos are finished pieces),
  **protocol 10** (build 63 does not connect to 62).
* Checked: headless (blueprint → materials → finished; reach, overlaps, support; snapping a foundation beside, a wall
  along an edge from three headings, a roof's eave on a wall top, a door into a doorway, a 6 × 6 m hip roof's four
  corners meeting at the top; swapping a wall for a window wall and a doorway; turning; taking down; roofs shelter only
  when finished; the saved blueprint) and `--build-test` in the game (the ghost and the left mouse; E; a 3 × 3 m hut with
  four walls, a thatch ridge roof, two peaks and a door; standing on its floor inside, sheltered; the door opening; the
  east wall swapped for a window wall; a 6 × 6 m house with a log hip roof). Host + guest: the guest saw all 26 pieces
  and placed its own campfire blueprint through the host.

## D122 — Over the shoulder when aiming (2026-10-18)
With the bow in hand (or building) the camera's centre — the aim — was Alden's head: the target hidden behind him. The
camera now slides 0.7 m over his right shoulder while the bow is held or building is open (*Interface → Over-the-shoulder
aim*, on; off = as before), and a small cross marks the screen's centre.

## D123 — Building after Tom's first try: walls on the deck, foundation height, stilts (2026-10-18)
Tom (build 63, swamp, dumps 130414 and 130944): after placing a foundation, the wall's ghost went **under** it; only
once a wall blueprint stood there did the next one go on the deck. Cause: the aim often slips past the deck's edge onto
the ground 0.3 m lower, and a wall hanging from the edge (its top points on the deck's edge points) has as many joints
as one standing on it and is *closer* to that aim. The snap now **prefers the side of the surface you aim at** (the hit's
normal) **and up over down**: a body behind the aimed surface costs 0.8 per metre, one below the aim 0.25 per metre.
Headless: a wall aimed at 13 points on and just outside a foundation's edges from 8 headings — the old scoring put 48
of 104 under the deck, now none; in the game (`--build-test`) a wall aimed at the ground just past the deck stands on it.
**Foundation height** (Tom: "change the height so it is not only sticking to the ground"): placed freely, a foundation
now stands **level above the highest ground under its corners** (no corner sinks into a slope); **Page Up / Page Down**
raise or lower it by 0.25 m (Shift: 1 m), **Alt + wheel** by 0.1 m, **Home** resets — the menu shows the raise. A new shape,
**Foundation on stilts** (6 logs, legs to 6.2 m, braced, deck 1.5 m up by default): for swamps, shores and steep ground.

## D124 — A build menu with pictures (2026-10-18)
Tom: "a nice interface with previews of the elements I'm building". The text bar is replaced by a menu along the bottom
(`WorldLab.BuildMenu.cs`): the categories as tabs, the current category's shapes as **cards with a picture of each piece**,
the materials (Logs / Thatch), the chosen piece's cost against what you carry (red when short), and what the ghost is
doing (snapped / free and raised / why it cannot go there), plus the keys. The pictures are rendered in the game from
each piece's own model (`PieceIcons.cs`: a small off-screen viewport with its own world and light, one piece every two
frames, kept), so they always match what is built — the campfire and lean-to too. With the cursor free (Tab) the tabs,
cards and materials can be clicked. The key help (F1) hides while building. Return point for the text bar: build 63.

## D125 — Aiming the bow with the right mouse (2026-10-18)
Tom: "when I hold the right mouse button, a kind of focus — an aiming mode." With the bow in hand, holding the **right
mouse** eases the camera in close behind the shoulder over 0.45 s (to 2.2 m, a little farther right), narrows the view by
up to a third (a gentle zoom) and slows the mouse by 45 % for a steadier aim; Alden faces where you look. Draw and loose
with the left mouse as before. (Tom wrote "zooms out": taken as moving into an aiming view — a one-line change if he
meant pulling back.)

## D126 — Finding animals (2026-10-18)
Tom found no animals. Main cause, mine: the in-game tests set *Simulation → Animals* to none and the game saved it into
Tom's settings (they ran with his user folder). His setting is set back to *normal*; tests now use an override that is
never saved. Also: where two biomes blend (a swamp's edge into forest), animals of either may live (both biomes' tags);
**deer** also live in wet lowlands (swamps, marshes, fens), **stags** in lowlands; groups appear 70–150 m away (was 90–170)
and up to 12 per player's surroundings (was 9). At Tom's swamp spot: 13 animals within 230 m after 45 s (8 deer, 5
wolves; `--census=45`). A HUD line tells how many animals are within 230 m and where the nearest is ("nearest deer 78 m
W"), or that they are switched off. Hot biomes (desert, savanna, jungle) still have none: the pack has no animals for them.

## D127 — Taking down and changing pieces with the mouse; campfires on decks; arrows found again (2026-10-18)
Tom (build 64): "I need to be able to dismantle and build objects; the campfire must be allowed on the floor, not only
on the ground; a mode that lets me use the mouse while building — selecting what to place and changing the type of a
placed blueprint; a way to retrieve arrows if I find them."
* **The campfire and the lean-to could not be aimed at** (drawn in code, they had no collision), so they could not be
  taken down or swapped. Every piece now has something to aim at; theirs is a box on the aim-only layer (nobody bumps
  into it).
* **Ground pieces stand on floors and foundations too**: a piece that may stand on the ground is also supported when its
  origin is on the top of a floor or foundation (`Building.OnFloor`) — a campfire on the deck, a free wall on a floor.
* **Choosing with the mouse**: **Tab** while building frees the cursor over the menu (a gold title says so); a click on a
  category tab changes the category, a click on a piece's picture picks it and goes straight back to placing it. Tab or
  Esc returns without changing.
* **The right mouse on a placed piece** (building open) opens its menu at the screen's centre: what it is (a blueprint's
  needs), **every shape of its category in every material** as pictures — a click changes it (blueprint or built: its
  materials come back and go into the new one) — and **Turn it round**, **Bring materials**, **Take it down**, **Close**.
  The right mouse elsewhere still closes building; the middle mouse and Backspace still take the aimed piece down.
  Every piece's picture is made as soon as building opens (about a second), so no menu waits for one.
* **Arrows**: a missed arrow is left where it fell 85 % of the time (was 65 %), one that struck an animal is in its
  carcass 75 % of the time (was 50 %). An **E prompt** under the screen's centre now says what E will do — pick up an arrow
  (or logs, a pack…), butcher the deer, bring materials to the aimed blueprint, open the door, put wood on the fire, pick
  up the stone — so a lost arrow is found by walking over it.
* Checked: headless (a campfire on a deck and not in the air, taken down again; arrows) and `--build-test` (a campfire on
  a lone foundation's deck, aimed at, its menu, choosing with the mouse, taken down by aiming at it).

## D128 — Testing tools (2026-10-18)
Tom: "a menu or a checkbox in the crafting menu so I don't have to chop down a lot of trees before I start testing."
A sandbox rule **Simulation → Testing tools** (off by default; in multiplayer the host's), also a checkbox in the pack
(I; a joined player sees the host's choice). On: **blueprints are built at once without materials** (recorded as
supplied, so taking them down gives the materials back), and the pack shows **Give materials** (60 logs, 60 branches, 60
plant fibre, 30 stones, 20 bones, 10 hides, berries) and **Give weapons and tools** (axe, knife, spear, bow, 40 arrows,
sword, rod, bait, roast meat) — the host checks the rule.

## D129 — Snapping that does what you turn it to; more snap points; steep stairs; fixes (2026-10-18)
Tom (build 65, dumps 133310, 133701, 142416): building is not versatile enough — "maybe more snapping points"; stairs
and half floors would not turn; picking a piece with the mouse placed it at once; a tree being chopped could be walked
through.
* **More snap points**: foundations and floors have a **0.75 m grid over their whole top** (25 points; a half floor 15),
  walls and half walls points every 0.75 m along their bottom and top, gables and peaks along their bottom (and the
  middle of a gable's slope), roof slopes and ridges every 0.75 m along their eaves and top. Inner walls can stand on any
  grid line of a deck, half floors, stairs and walls can sit at quarter positions, foundations can be staggered.
* **The player's turn decides the facing**: a snapped piece faces the quarter turn nearest the way you want it (the
  camera's heading, plus R in **90°** steps, the wheel in 15°) — a quarter turn away now costs more than a few meeting
  points, so snapping finds the *place* and you choose the *direction* (Valheim's way). Facing a foundation's edge, a wall
  lies along it; turned a quarter, it stands across the deck as an inner wall. Only **doors** still line up with their
  doorway by themselves (tag `align`).
* **Steep stairs** (3 m up over 3 m: 45°; Stairs → V): a staircase fits inside one 3 × 3 m room (the 4 m stairs do not).
* **Picking with the mouse no longer places**: the click that picks a piece (or a piece menu's button) was still held
  when the cursor was captured again and counted as a placing click; it is swallowed — the next click places.
* **A tree being chopped keeps its collision**: from the first hit it is drawn on its own (it can shake and fall), out of
  the forest's tiles — and their collision with it. It now carries its own trunk collision until it falls. Checked in the
  game: one hit, a probe in the trunk finds it solid (0 colliders before the fix, 1 after).
* **Dumps (F9) carry the building state**: what you hold, the chosen piece, turn and raise, the ghost's place and why it
  cannot go there, the pieces within 25 m (kind, place, turn, blueprint), the animals near and the pack.

## D130 — Snap points shown (2026-10-18)
Tom: "could we make the snapping points toggleable, visible or invisible?" While building, small dots (drawn through
walls) mark the snap points of the pieces within 10 m of the ghost (pale blue), the ghost's own (yellow, larger) and the
ghost's points that meet a piece's (green) — so you see where a piece can join and that it did. **P** while building
switches them; *Interface → Show snap points* (on) remembers it.

## D131 — The bow hits where you aim; arrow trails (2026-10-18)
Tom: "there seems to be an offset when aiming a bow; it's hard to tell if I'm aiming correctly; a small trail after the
arrow to see the arc, fading out."
* **The offset was the drop**: the arrow left toward the point under the crosshair and fell on the way (about 1.6 m at
  30 m at full draw, much more with a short draw). Now the shot is **raised just enough to come down on that point**
  (the lower of the two ballistic arcs for the arrow's speed; beyond its reach, 45°), so a part-drawn arrow lands on the
  crosshair: in the game, 0.00 m from it at 30 m. Setting *Interface → Bow aim*: *allow for the drop* (default) or
  *straight* (as builds 63–66: hold over yourself). The arc stays real — longer shots fly visibly higher.
* **An animal under the crosshair is the target**, not the ground behind it (animals have no physics shape, so the aim's
  ray passed through them and the drop was allowed for the ground beyond: arrows went over the stag). Their body test is
  now exact (closest points between the ray and the body's axis) instead of nine samples along the segment.
* **Arrows fly the exact arc** from where they were loosed (no drag, computed from the time since): the same on every PC
  and at any frame rate, and what the aim allowed for (the frame-by-frame flight with drag fell ~1 m short at 30 m).
* **Trails**: a thin pale ribbon behind every arrow (yours and others'), turned to the camera, each part fading over
  1.4 s — the whole arc visible for a moment, gone shortly after the arrow lands. *Interface → Arrow trails* (on).
* The E prompt hides while drawing or aiming.

## D132 — Tracking and scanning, blood, sneaking, stamina, aiming from either shoulder (2026-10-18)
Tom (build 67, after his first deer): blood where an animal is hit; a Soulmask-like scan key that highlights the
terrain's interactable things and shows animal tracks that stay for a while (a base for a tracking skill and skill
levels later); sneaking to approach animals; the bow in the right hand; a key to switch the camera's shoulder while
aiming; aiming should slow you down — stamina; he could not see the loose stones.
* **Blood**: when an animal's health falls (it comes with the positions, so every PC sees it), a burst of dark red drops.
* **Tracks**: every animal this PC sees leaves a pair of prints every 1.2 m (smaller for foxes and wolves), kept 5 minutes,
  hidden until you scan. **Z scans**: a ring sweeps out 45 m in a second; what it passes is marked for 20 s (fading in the
  last 5): the 30 nearest loose stones and berry bushes (named within 15 m), arrows, piles and packs, carcasses ("deer
  (butcher)"), blueprints and what they need, animals with their distance (to 72 m) — and the tracks light up amber. A
  6 s rest between scans. The radius and the tracks' lifetime are constants a tracking skill will raise later.
* **Loose stones** are drawn, but at 15–25 cm and partly sunk they disappear in dense grass (Tom's grass density 3): the
  scan marks them and the E prompt names the one at your feet. (Bare ground around them would change the ground
  cover's generation: left for Tom to decide.)
* **Sneaking**: **C** crouches (walking only): 2.2 m/s, the body low; animals hear a sneaking hunter at 35 % and see them
  at 60 % of the usual distance (the top bit of the state's held byte tells the host). Flying stands you up.
* **Stamina** (with *Hunger and cold* on): sprinting spends 16 a second (about six seconds from full), a jump 8; it
  refills at 14 a second standing, 8 walking, half as fast when hungry or cold; at 0 you are out of breath until 30.
  **Aiming or drawing the bow** slows you to 2.6 m/s and allows no sprint. The needs line shows it.
* **V switches the shoulder** the camera sits over (eased); **Interface → Bow hand**: right (default now) or left (builds
  63–67).

## D133 — Smaller pieces; walls on upper floors (2026-10-18)
Tom: "a little bit more blocks, like quarter blocks, half blocks"; walls aimed at a second floor snapped to the floor
below (dump 154613: wedged between the storeys — its top on the upper floor's grid, its bottom on the foundation's,
twice the joints of a wall standing on the floor). New pieces (Blender): **half foundation** (3 × 1.5 m, 2 logs),
**quarter foundation** (1.5 × 1.5 m, 1), **quarter floor** (1.5 × 1.5 m, 1), **narrow wall** (1.5 m wide, 2), **narrow half
wall** (1.5 × 1.5 m, 1), all on the 0.75 m grid. The snap now charges **2.5 per metre for a body behind the surface you
aim at** (was 0.8), so a wall aimed at a floor stands on it; a test builds a foundation, a wall and an upper floor and
aims at the upper floor from eight places and headings. (A first try capping the joints at five broke ridge roofs,
which truly meet ten points: reverted.)

## D134 — Building and hunting after build 68; a sonar scan (2026-10-18)
Tom (build 68, dumps 164310–165142): a wall would not go somewhere ("something is in the way", nothing visible), then did
from a higher spot; toggleable shadows for blueprints; wolves bit him through the floor of a high foundation; grass and
stones could be gathered from up on a platform; the scan should look like sonar — a wave growing from the player that
lights the surroundings — and scanned animals could glow for a while.
* **Nothing blocks unseen**: when a piece is in the way, the bar names it (kind and id) and it **flashes red** while it
  blocks. The overlap test shrinks long sides a little more than thin ones (walls meeting in an L touch exactly side to
  end; a test at Tom's corner, turned 208° and 210 km out, nudged both ways). The dumps did not catch the blocked moment;
  the likeliest cause is the facing (D129): from his first spot the camera turned the wall across the one beside it.
* **Blueprint shadows**: *Interface → Blueprint shadows* (off = as before).
* **Bites need the same level**: a predator bites only within 1.6 m up or down — on a platform you are safe; it waits
  below (animals still walk through pieces).
* **Gathering on your level**: stones and berries within 1.6 m of your feet's height, grass only with your feet on the
  ground there; the host refuses foraging more than 2 m above the ground.
* **Sonar scan** (`ScanWave.gdshader`): a screen-filling pass reads each pixel's world position from the depth buffer and
  lights a 3 m band where its distance from the scan's centre is the wave's front (out to 45 m in 1.4 s), leaving a faint
  rippled tint behind it that fades over five seconds. Scanned animals (within 72 m) **glow** (`AnimalGlow.gdshader`: a
  rim of light laid over their materials, seen through grass and trees) for 12 s, fading. *Interface → Scan look*: sonar
  wave / ring (build 68).
* **Next (Tom)**: diagonal walls — snapping at 45° with their own turning steps (a diagonal wall piece 3·√2 m long, points
  on the diagonals of foundations and floors, and triangle foundations and floors to close the corners).

## D135 — Diagonal walls, triangles; animals go round trees and buildings (2026-10-18)
The last pieces of the multiplayer proof of concept (§14.a step 1; Tom: "allow players to build diagonal walls — rotate
and snap them diagonally with different rotation steps").
* **Diagonal walls** (full and half height, 3·√2 = 4.24 m long, 4 and 2 logs) with points every 1.06 m along their bottom
  and top: corner to corner across a foundation or floor their points meet the corners, the quarter points and the middle
  of the 0.75 m grid. Pieces tagged `diagonal` snap in **eighth turns** of what they join and **R turns them 45°** (the
  rest: quarter turns, R 90°). **Triangle foundation** and **triangle floor** (half of a 3 × 3 m square cut along its
  diagonal; 2 and 1 logs) close the corners: their overlap box is the triangle's core, so two complete one cell, while the
  same triangle twice or a square over them is in the way.
* **Animals go round obstacles** (host): steering probes a body length and a stride ahead in nine directions for water,
  too-steep ground, **tree trunks** (from the world's tree lattice, so it works wherever the animals are, not only near
  the host) and **finished building pieces** (a point at the animal's back height inside a piece's box, grown by its body:
  walls, stairs and low decks block; a deck high on stilts can be walked under); a step into an obstacle is not taken. An
  animal already inside one (spawned in a thicket) ignores obstacles until it is out. Loose rocks are not seen (only the
  drawn tiles know them; the slope check keeps animals off boulder fields). Cost: none measurable (33 → 32 FPS with 24
  animals in a dense forest at Tom's settings).
* Checked: headless (a diagonal wall corner to corner on both diagonals, five points meeting; triangles beside a square
  and completing a cell; a deer fleeing at a trunk goes round it — without the avoidance it ran through, 0.10 m from the
  trunk's centre; a deer fleeing at a row of walls never inside them) and `--build-test` (a diagonal wall and a triangle
  foundation built, pictured).

## D136 — Walls and stairs on edges (2026-10-18)
Tom: "can diagonal walls and other elements — diagonal doorways and doors — snap to a diagonal line by themselves? Or a
better way?"; "we will need diagonal steps to snap to diagonal triangle floors." Point-to-point snapping left the size
and the angle to the player (a diagonal wall was a shape of its own, turned by hand) and caused most of the odd
placements (walls wedged between floors, turned across a deck). Walls and stairs now attach to **edges**, as in
Soulmask and Conan Exiles:
* **Every floor and foundation has edges** (`edges` in `gameplay_pieces.json`): its sides, the lines through its middle
  (inner walls), a square's two diagonals, a triangle's long side; **a wall's top is an edge** (walls stack).
* **Walls come in families** (`family` + `length`): wall (3 m, narrow 1.5 m, diagonal 4.24 m), half wall (the same three),
  window and doorway (3 m and diagonal: new diagonal window and doorway models), gables and peaks (3 m). You choose the
  **shape** (V; the menu shows one card per shape); the **edge picks the size**: aimed near a foundation's diagonal, a
  doorway is the diagonal doorway; on a half foundation's short side a wall is the narrow one. The wall is centred on the
  edge, facing the side nearest the way you look (R flips it). Doors still line up with their doorway, so a door in a
  diagonal doorway is diagonal. Swapping a placed wall (aiming at its middle, or its right-click menu) keeps its size.
* **Stairs attach by their top** to an edge, slid along it to the nearest quarter of it, **running up onto the piece**
  that has the edge (only when you clearly face the other way, up from beneath it): onto a triangle's long side they come
  out diagonal by themselves.
* **Which edge**: the nearest to the aim within 1.6 m, an inner line costing 0.25 m and an edge askew to the view up to
  0.4 m — where a side and the middle line meet, the side you look at wins. No edge in reach (or Ctrl): the point snapping
  as before (floors, roofs, doors and the camp pieces always use points).
* Checked: headless (a wall near the diagonal is the diagonal wall corner to corner, near a side the straight one, on a
  half foundation's short side the narrow one; doorway and window near diagonals are the diagonal ones; steep stairs up
  onto a triangle's long side, diagonal, their top on it; stairs up onto a foundation's side) and `--build-test` (a
  doorway aimed at a diagonal is the diagonal doorway, a door in it, steep stairs onto a triangle's long side; the earlier
  houses built through the edges).

## D137 — Vertical half and quarter walls, fences; stairs on floors, floors over rooms; a crash on edges (2026-10-18)
Tom (build 71): "we're missing half a wall — we have the horizontal one, not the vertical; and maybe a quarter wall; and
a fence"; stairs could not be placed on floors and foundations (no second storey); a floor put on walls snapped in the
middle (dump screenshots).
* **Half wall, vertical** (1.5 m wide, full height) and **quarter wall** (1.5 × 1.5 m) are shapes of their own again
  (build 71 had hidden them as sizes of the wall): on a 3 m edge they **slot into the half nearest the aim**; the
  horizontal one is now called *Half wall, horizontal*. Walls and half walls on a 1.5 m edge still use them by themselves
  (`smaller` in the content file).
* **Fences** (new category *Fence*): a 3 m rail fence, the diagonal one, the narrow one (posts into the ground, two rails;
  1 log and 2 branches); on floor and foundation edges like walls, or freely on the ground, **chained end to end**,
  turning at the joints in 45° steps.
* **Stairs aimed at the top of a floor or foundation stand on it** (by their points, toward the next storey) instead of
  hanging from its edge; aimed at an edge from outside, they still run up onto it.
* **Floors join others only by the points of their outer edges** (`joins`), and a floor whose middle lies over a floor or
  foundation a storey below gets a 0.8 bonus: on a room's walls a floor lies over the room, a half floor along the wall,
  inside.
* **A crash**: placing on an edge a hair shorter than its nominal length (2.9999999 m for 3, from rounding) made a clamp
  throw and the ghost stop updating — build 71's stairs on 1.5 m edges too. Clamped safely now.
* Checked: headless (vertical half and quarter walls in either half of a side; fences on a side, on the diagonal, chained
  on open ground and turned 45° at a joint; a floor aimed at any of a room's wall tops lies over the room; a half floor
  along the east wall, inside; steep stairs aimed at the deck stand on it) and `--build-test` (vertical half and quarter
  walls, two fences chained on the ground).

## D138 — The real multiplayer test: 12 players hunting and building (2026-10-18)
GAMEPLAY_DESIGN §14 step 2 / §14.a item 2: 4–12 players with hunting and building, host load, bandwidth, sync.
**How it was run**: no twelve people, so **bot players** (`Game/Rewrite/Net/NetBots.cs`): a joined game started with
`--bots=N` opens N more connections to the host, each its own player with its own client part, sending exactly what a
player's PC sends — positions 20 a second, `Give` (testing tools), bow shots (`Shot` + `Shoot`), `Butcher`, `Place` of
log huts (4 foundations, 8 walls snapped with `Building.SnapPiece`, a campfire), and `Dismantle` of the oldest hut. They
walk on the ground this PC built and draw nothing. `--bot-spread=m` (0: together; 3000: each in a place of its own),
`--bot-huts=n`, `--net-run=s` (summary and quit; the host turns on testing tools and **many** animals for the run, never
saved), `--net-lag=ms[,loss%]` (a simulated slow line). The bot carrier and/or the host can run `--headless`, so two games
on one PC do not share the GPU. `TEST_MP_BOTS.cmd [address] [bots] [spread] [seconds]` for Tom: bots into his own game.
The network log gained the host's load each second (players, animals, objects, frame times, the server part's time, the
animals' thinking and messages, the world queries they make, main-thread steps, GPU time, draw calls), and every 10 s a
**BOTS** line (bytes per bot by kind, actions done and refused and why, how long the host took to answer, gaps between
positions, objects each bot knows, how far from their true place this PC draws them). Place: Tom's forest from dump
190242 (`--at=-40494.721,-105936.31`), 12 players = host + carrier + 10 bots, late joiners with `--guest-check`.

**Found and fixed**
1. **Bandwidth**: each player received **26 KB/s** (host upload ~300 KB/s for 12 together): positions 11 KB/s (46 bytes a
   player, doubles), animals 14 KB/s (~40 bytes an animal, its kind as a string). Now **compact** (protocol 11): positions
   26 bytes a player (offsets from one point, half-float velocity), each player is not sent itself, players farther than
   400 m 4× a second instead of 20 (`NetServer.NearPlayers`); animals 18 bytes (kind as an index, centimetres from the
   player, 1/65536-turn heading). Together: **14 KB/s per player (host ~160 KB/s, 1.3 Mbit/s)**; apart: **7.6 KB/s
   (host ~85 KB/s)**.
2. **Host CPU, players apart**: 12 places = ~350 animals; their thinking took **250 ms a second** of the host's main
   thread (48 fps, frames up to 45 ms). 80 % of it was the trunk check (`IWorldQuery.Obstacle`, ~5,000 calls a second
   at 27 µs, each growing the trees of its lattice cells again from terrain, biome and rivers). Each cell's tree is now
   worked out once (cache, felled trees still checked live): **5 ms**; the animals' total **~35 ms a second**, host
   steady **60 fps**.
3. **Placed objects were found by walking all of them** (`PlacedObjects.Near`: animals ten times a second, building
   ghosts, the rules): a 16 m grid now, kept up to date through moves and network copies (test *placed objects found by a
   grid*).
4. **A joined PC's time grew with every piece built**: each frame, every object view was moved and its children searched
   for flames (2 ms a frame at 206 pieces, climbing). Views are now placed when they change or the floating origin
   moves; fires keep their flames and light, found once. Flat at ~1 ms a frame from 13 to 492 pieces.
5. **Errors when several players left at once** ("Unable to send packet on channel 0") came from Godot's server relay
   (notices of others joining and leaving, which the game does not use): off; nothing is sent to a closing connection.
6. A window sized on the command line (`--window=`: tests, benchmarks, TEST_MP windows) no longer saves its size into
   the player's display settings; `--guest-check` accepts a campfire built at once when the host has testing tools on.

**Measured after the fixes** (Ryzen 9 5950X, RTX 3080, all on one PC): host with 12 players together, ~45 animals, 400
pieces: 60 fps, server part ~40 ms a second (animals ~35), GPU 8 ms a frame (host alone: 9 ms; the earlier 25 ms and 45
fps were the second game window sharing the GPU). A joined PC drawing 11 players, ~50 animals and 500 pieces: GPU
9–11 ms, 60 fps. **Sync**: every bot and the carrier always knew the same objects as the host (all 413 / 492 / 373 in
the runs); positions arrive every 50 ms (far ones 250 ms), drawn **0.3–0.4 m** from where the player really is (100 ms
interpolation; **0.6 m, max 1.7 m** with 320 ms round trips); actions answered in 15–40 ms locally, **~350 ms** at
`--net-lag=160,1` (the Brazil line); late joiners received all pieces (316–444) and the animals near them, and placed a
campfire through the host. Not measured here: real routers, playit.gg's relay under 12 players' traffic, Tom's upload.
**Next for the test with people**: Tom hosts, friends join (and `TEST_MP_BOTS.cmd` fills up to 12); the logs of both ends
tell the rest.

## D139 — The torch in mist: a halo at the flame (draft, Tom to pick); mist in dumps (2026-10-18)
Tom (dump 221438, build 57): the torch lights the ground fog evenly far into the night — far trees stand dark against an
orange haze. **Reproduced** on build 73 with Tom's Reproduce line once a mist bank sits round Alden (the banks drift
with the wind and the drift was not in dumps): the torch's light (16 m, fog energy 1, Godot's default) lights all of the
bank within its reach evenly — a 30 m orange ball the trees stand in. Only with the fog's frame-to-frame smoothing on,
which still shots switch off. Also in the same shots: **the smoke as white balls** at night — unshaded dark grey,
raised to white by the night's exposure (the torch's own light already skipped it, D98).
* New setting **Lighting and effects → Torch in mist** (`fx.torch_look`): *build 72 (even glow)* — the default until
  Tom picks — or *halo at the flame*: the torch's light lights the ground as before but the fog only at 0.12; a second
  light without shadows, lighting no surfaces (cull mask 0), only the fog (energy 3.5, 5 m, falling off steeply) makes a
  glow round the flame that fades within a few metres; the smoke is shaded (moonlight and sky, so dark at night).
  Without mist the two look the same on the ground (shots compared).
* Test tools: `--shot-live` (a `--world-shot` that keeps the fog's smoothing), `--mist=amount[,1]` (mist forced; `,1` a
  bank everywhere — a test-only shader input, 0 in play), and dumps now carry `--mist-drift=x,z` and `--wet=ground,puddles`
  in their Reproduce line, so the same mist comes back.
* Captures (top build 72, bottom halo): `artifacts/torch/torch-in-mist-…jpg`, `torch-no-mist-…jpg`.

## D140 — Smoke from Tom's texture, for torches and campfires (2026-10-18)
Tom added `smoke_particles_texture.png` (a 256 px puff with soft alpha): "add this texture for smoke for torches and maybe
campfires". Moved to `Assets/Effects/smoke_puff.png` (mipmaps on: smoke is seen from afar). One emitter for both,
`Game/Rewrite/SmokePlume.cs`; each puff turned its own way and slowly spinning, so the one picture does not repeat.
* Setting **Lighting and effects → Smoke** (`fx.smoke`): *smoke texture* (default, Tom asked for it) or *build 72 (soft
  dots, torch only)* — build 72's torch smoke unchanged, and no campfire smoke, as before.
* The textured smoke is always lit by the scene (moon, sky, sun), so it is not raised to white at night (D139); the
  torch's lights skip it (its layer), a campfire's firelight lights it — a warm glow over the fire at night. Near-white
  ramp: grey picture × grey ramp under daylight read almost black.
* **Campfires smoke** while finished and burning (not as blueprints, not once the fuel is out): a taller, slower plume.
* Tom (first look): the torch's smoke "starts a little too far off the torch … denser, more particles"; the campfire
  looked good. Cause: the first puffs were clear and tiny, seen only after the wind had carried them toward the camera.
  Now visible from the flame's tip, bigger at birth, 36 instead of 18.
* Fixed on the way: a newly built campfire's first puffs started at the scene's origin (the view was placed a frame
  later since D138) — object views are placed when created. `--shot-campfire` (captures): a lit campfire beside Alden.
* The texture is Tom's own (self-made), noted in `Licenses/README.txt`.

## D141 — Caustics by the sun; a shorter scan wave, items glow; crouching bends the waist (2026-10-18)
Tom on build 74 (dumps 214459, 214534, 214828):
* **Caustics bright at dawn and at night** (a white net on a pond bed, the sun 4° up): the water shaders added a fixed
  amount (`0.4 + ground`) whatever the light. Now scaled by a global `caustic_light`, the direct sun the caustics focus:
  smoothstep from 2° to 30° of sun elevation, less under a storm and an overcast (Atmosphere). Setting **Caustics**
  (`fx.caustic_light`): *by the sun* (default) or *build 74 (always)*. Water.gdshader, WaterExperimental.gdshader,
  WaterSea.gdshaderinc (all the water styles).
* **The scan's circle should fade sooner, leaving the marks**: the sonar wave and its tint are gone by 3 s (were 6 s);
  the marks stay their 20 s, the glows their 12 s. **Items glow like animals**: stones and berry bushes get a copy of
  their own meshes wearing the glow (in the marks' colours: grey-white, pink), shown as the ring reaches them;
  carcasses, piles and blueprints get the glow over their own meshes. `--scan-test` takes a third picture at 4 s.
* Found on the way: the textured smoke's **backlight** (D140) stopped the sonar wave from drawing while a torch smoked
  (the wave showed only round Alden). Backlight off.
* **Crouching bent the legs**: the figure's legs are rigid, swung forward from the hip into the ground. Now the body
  from the belt up hangs from a waist pivot that leans forward (0.55 rad), the head from a neck pivot turned back
  (85 %), so the gaze stays almost level; the legs stand one before the other, angled so both feet reach the ground,
  0.1 m lower. Built in Character from Visuals.Person (unchanged: the original game uses it). `--shot-crouch`.
* Checked: `--hunt-test`, `--build-test` (weapons and tools hang from the arms, now under the waist), captures of
  each change.

## D142 — Rays like Unity HDRP's as M2's target; heavy effects stay player settings (2026-10-18)
Tom, after trying Unity HDRP: its volumetric lighting (volumetric fog lit through the sun's shadow map — crepuscular
rays / god rays) is the quality he wants for the forest rays. Godot 4.7 has the same family of technique (a froxel
grid, shadow-mapped lights, temporal reprojection); it falls short by default on grid resolution (ours 96 × 96 × 96 over
180 m), on denoising (reprojection only) and on per-light controls. M2's plan (HANDOFF "Next" item 3): captures beside
Tom's HDRP screenshots, then tune the native fog (finer grid, shorter length, sun energy, anisotropy) with benchmarks,
and only if that falls short, our own ray-marching pass.
**Rule (Tom): settings that may be heavy for some GPUs and PCs stay selectable in the options, also in the finished
game**, so players choose: the volumetric fog's resolution and the rays' quality join *Camera and performance* (or the
effect's own page) as levels with an *off*, and presets (M6) only set them. This adds to CLAUDE.md's rule that visual
changes stay switchable: switches made for comparing looks may go once Tom picks; performance and quality levels stay.

## D143 — M2 rays at sunrise: tuning Godot's own volumetric fog; A2 draft, fog quality levels (2026-10-18)
Step 1–2 of M2 (D142). Tom's HDRP screenshots are not in `docs/references/` yet: captures made without them.
* **Scene**: suite `rays2` — `rays-sunrise` (first person, facing the sun) and `rays-sunrise-turn`, 05:24 (sun ~10° up,
  summer, latitude 45), mist forced at 0.35 (new scene option `"mist": [amount(, 1)]`), Forest rays A, light model 1,
  `patch32` at [-3141.8, 2362.6]. The old `art-forest-shafts` place faces a hillside at sunrise (the sun behind it):
  the new spot came from **`--ray-spot=x,z,azimuth[,elevation[,radius]]`** (developer tool: dense temperate forest on
  level ground whose land toward the sun stays below it for 1.5 km). Dense there: no 9.5 m clearing for the
  third-person camera, so the shots are first person. Captures hide the gameplay HUD too (needs line, prompts).
* **Rays A as in build 75**: an even faint haze; no shafts visible at sunrise.
* **Tuning** (`--ray-dev=key=value,...` developer tool; RTX 3080, profile high, 1920×1080, GPU ms against 25.4):
  froxel grid 160 × 160 × 128 +0.8 ms, 256 × 256 × 160 +3.2 ms (visibly smoother shafts); the grid, the filter and a
  shorter fog (80 m, spread 3) alone change almost nothing visible — the rays appear only with **more sun into the
  forest air (×8 instead of ×2.8), less sky light injected into the fog (0.15 instead of 1: it filled the shadow lanes)
  and stronger forward scattering (0.75)**: shafts from the sun through the crowns and short horizontal shafts between
  the trunks at ground level. Lower anisotropy (0.45–0.6) with denser air softens the glare round the sun but blurs the
  shafts; views across or away from the sun stay dark in every variant (shadowed air, little side scatter).
* **Not reached with Godot's fog**: HDRP's many crisp lanes across the whole frame. Remaining options: denser/brighter
  air near the ground only, or step 3 (our own ray pass through the shadow map) — after Tom compares with his screenshots.
* **Switchable** (defaults unchanged): *Forest rays* gains **A2: sharp rays (M2 draft)** (density 0.03, sun ×8,
  anisotropy 0.75, ambient 0.15, fog length 80 m and spread 3 — blended in with the forest, back to build 75 values
  outside it). New **Camera and performance → Volumetric fog quality** (`perf.fog_quality`, D142 rule): *off* (no
  volumetric fog at all: rays A/A2, mist patches, the torch's glow) / low 64³ / **build 75 96³ (default)** / high
  160 × 160 × 128 / very high 256 × 256 × 160.
* Captures (local, `artifacts/rays/`): `m2-sunrise-A-vs-A2.jpg` (A vs A2, same frames, grid 160), `m2-sunrise-tuning-variants.jpg`.

## D144 — Rays seen from the side: forward scattering as a slider; the noon sun; test --set not saved (2026-10-18)
Tom on build 76 (dumps 232115, 232214, 232225): A2's shaft through the crowns looked good, but turning away it was
gone — "only when I look at the sun, or the sun is on the screen". Cause: Godot's fog has one phase function for the
whole volume (Henyey–Greenstein); A2's anisotropy 0.75 sends ~650× more light straight forward than sideways, so a
shaft lights up only within a few tens of degrees of the sun. Reproduced from his dump at four yaws.
* New setting **Forest rays A2: forward scattering** (`fx.ray_scatter`, 0.2–0.85, default 0.75 = build 76). Less
  forward scattering throws less light toward the camera, so the sun's energy into the air rises as it falls (×8 at
  0.75 → ×20 at 0.3). At 0.3 the shaft toward the sun is nearly as bright and the side and back views gain lit haze
  and soft lanes, at some cost in contrast. Tom to pick by playing (no HDRP screenshots: his eye is the reference).
* **"The sun at zenith is not above my head"**: his Season is *winter* at latitude 43.6°, so the noon sun reaches
  90 − 43.6 − 23.4 = 23° (8.9 h of daylight). Correct astronomy: in summer it reaches ~70°, overhead only in the tropics.
  No change.
* **Command-line `--set` no longer saves** into the player's settings (`GameSettings.Override`): a Reproduce run with a
  changed value would have kept it in Tom's settings file. (Earlier runs only wrote his own values back.)
* Game window on the other monitor: `display.cfg` remembers monitor 2 (saved when the window was last moved or
  resized there); test runs open on the saved monitor too. Settings → Display → Monitor picks it. No change.
* Capture: `artifacts/rays/m2-dump232214-scatter-0.75-vs-0.3.jpg`.

## D145 — Setting the clock passes no time for the body; test runs never autosave (2026-10-19)
Tom on build 77: "why am I getting teleported back to the spawn location?" — while dragging the time slider to test
the rays in winter (Warmth 26 in his dumps). The needs (and fires, animals) took the clock's change each frame as time
lived, ignoring only jumps over 2 h; a slider dragged a little each frame passed them all. `--clock-sweep-test`
(headless: 06:00 → 18:00 in 0.05 h steps, winter, needs on): before, Food 78 → 54, Warmth 54 → 34, Health 100 → 89
per sweep — a few sweeps and he froze to death, and dying starts a new life at the world's start (D115). Now
`GameClock.Jumps` counts every set (slider, --hour, a loaded save, a snap to the host's clock) and a frame with a jump
passes no time: the same sweep leaves Food 78, Warmth 54, Health 100. A fix, no switch.
* My capture runs on Tom's PC (23:29, 23:48) had written `autosave.twsave` into his saves (the autosave ran in test
  runs too). Autosave is now off in shots, smoke runs and benchmarks.

## D146 — A2 through the day; a frozen capture run left its settings in Tom's file (2026-10-19)
* Suite **`rays3`**: the `rays2` spot turning at sunrise (05:24), morning (08:30, ~40°), noon (12:00, ~68°) and
  evening (18:30), *Forest rays* A2, fog quality high, every still at forward scattering 0.75 and 0.3. Sunrise,
  morning and evening: shafts as intended (0.3 adds milky haze). **Noon: the whole air went milky white** — a high sun
  lets far more light through the crowns and A2's ×8–20 boost floods it. A2's boost now eases from a 30° to a 65° sun,
  down to 35 % (draft, part of A2). Rerun (no freeze, run under a watchdog that stops it if its log stalls for 2 min;
  Tom's settings and saves unchanged, checked by hash): the veil is gone at both values, the shafts through the crowns
  stay; at 0.3 some haze remains. Morning (40°) keeps ~87 % of the boost. `artifacts/rays/m2-noon-before-after.jpg`.
* The rerun **froze** (00:20, between two noon stills while turning): 0 % CPU and GPU, nothing in Godot's log, no
  driver reset in Windows' log. Cause unknown; not seen in the earlier runs of the same suite. Killed after Tom saw it.
* **The benchmark wrote its test profile into Tom's settings file** while running (restored only at its end), so the
  killed run left 44 changed values (season, view distances, grass, clouds, V-Sync…). Restored from his dump 232225
  (the old file kept as `rewrite_settings.bench-left-20261019-0020.cfg`; *Forest rays A2: forward scattering* set to
  0.75). Now **settings are not saved while a benchmark runs** (`GameSettings.SaveSuspended`), so a killed run leaves
  the file as it was — Tom's rule that tests never save settings. Also: the fog grid reaches the renderer only when it
  changes (ApplyAll runs on every setting change; it was resent on each A/B still).

## D147 — Shafts with the sun behind a mountain; why nothing shows on a high peak (2026-10-19)
Tom on build 79: dump 005618 (taiga 1,896 m, facing the sun) shows a bright shaft "even though the sun is behind the
mountain"; dump 005742 (tundra 3,729 m) shows no sun effects at all: "is there a certain height where it works?"
* **005618**, rebuilt with one effect off at a time (`artifacts/rays/m2-dump005618-what-lights-the-air.jpg`): the glow
  goes only without *volumetric fog* or without *Forest rays A2* (light beams under clouds and the screen-space sun
  shafts change almost nothing). Without the sun's shadows the whole valley glows evenly, so the shadow map does shade
  the air: the band is the air past the edge of the mountain's shadow, where the sun slips past its shoulder (a real
  effect when the sun stands just behind a ridge). New probe **`--sun-block`** (with a dump's arguments): toward the sun
  the land rises above the sun's line from 120 m out (horizon 29.4° against a 17.9° sun) — the sun is hidden from
  Tom's spot, the air beside the peak is not. It reads strongly because A2 is on in this taiga (canopy from the forest
  density, though the trees there are sparse) with forward scattering 0.85 (Tom's value): very bright toward the sun.
* **005742**: no effect applies there. A/A2 need forest around and switch off 12–30 m above the ground; mist pools in
  valleys below the player; the light beams belong under the cloud deck (bases ~1,500 m above the sea; that shader
  places the deck 1,600 m over the camera wherever it is — wrong above the deck, to fix with M3); the sun was not
  hidden there (horizon 4°), so nothing cut shafts; the global volumetric fog is thin, even haze. No change yet:
  rays in open mountain air would be a new effect (Tom's call).

## D148 — Rays in open air: a draft pass through a terrain sun-shadow map (2026-10-19, in progress)
Tom wants shafts everywhere outdoors, not only in forests; his references (kept locally, not in git:
`artifacts/rays/reference-1-cloud-shafts.webp` — a stock photo with a watermark — and `reference-2-mountain-shafts.png`,
a game screenshot): shafts from a gap in the clouds over a fjord, shafts past mountain peaks at sunrise.
* Why Godot's fog cannot: it reaches ~180 m, the sun's shadow map 450 m, distant terrain casts no shadow (D147).
* **Draft**: setting *Rays in open air (M2 draft)* (`fx.air_rays`: off / low / medium / high = 24 / 40 / 64 steps;
  default off). `WorldLab.AirRays.cs` builds, on a worker thread, a 256² map over 20 km around the player: ground
  heights and each cell's **sun-shadow height** (the lowest height whose air sees the sun over every ridge toward it);
  heights ~0.15 s, shadows ~10 ms, again after moving 2.5 km or when the sun moves ~0.36°. `AirRays.gdshader`
  (full-screen, after the clouds in front of the land) marches each view ray: air below the shadow height is in a
  mountain's shadow, air under a cloud toward the sun is in the cloud's shadow (the deck at its real height, dimmed as
  the ground's cloud shadows); the haze's opacity is Godot's distance fog's, thicker low down and close above the
  ground. It **darkens Godot's haze where the air is shadowed and adds sunlight where it is lit**, so Godot's colours
  and aerial perspective stay (a first version that replaced Godot's fog went black at dawn: that fog's colour is
  mostly the sky's).
* **Where it stands**: the shadow geometry is right (probes and debug views: the sunlit share of the haze, the haze's
  opacity), no shader errors, Tom's files untouched in every run. Visible only exaggerated so far: a mountain's shadow
  as a dark wedge with a sharp edge across the sky (`artifacts/rays/m2-air-rays-first-shadow-wedge.jpg`). Not yet
  many shafts nor Tom's look. Found on the way: the light beams' cloud-cover dimming hid it under Tom's 52–80 % cover
  (removed for the pass); the near-cloud pass covered it (it now draws after); test spots above the cloud deck or
  wholly in one mountain's shadow show nothing by nature.
* Developer tools: `--air-preview=out.png[,yaw offsets]` (headless: the sunlit share of the air per view, from the
  same map), `--ray-vantage` (sunlit raised viewpoints with many lit/shadow changes toward the sun), `--sun-block`,
  `--ray-dev=air…` (airgain, airside, airsun, airshade, airdens, airhaze, airvalley, aircloud, airdebug 1/2/3).
* Also fixed: a Reproduce line's `--hour` was set at the start position's latitude, so the clock read another hour
  after the jump to `--at` (dump 005618: 10:59 instead of 10:40, sun 22.9° instead of 17.9°).
* Next: a finer map (more, narrower shafts), strength, a clear-weather test scene against the references, the cost.

## D149 — Air rays: the mountain blocks the sun; a finer map; a scene like the references; the cost (2026-10-19)
Tom: "keep going: finer map, strength, a clear-weather scene against my references, the cost". On the way, Tom: "it
still looks like the light is going through the mountain".
* **Light through the mountain**, three causes, all handled while *Rays in open air* is on: (1) Godot's distance fog
  glows toward the sun on every pixel — its sun scatter moves into the pass, where only sunlit air gets it, and the
  sky's glow returns by the sunlit share of the air toward that point of the sky (a peak's shadow runs through it);
  (2) the screen-space sun shafts smear the bright sky across the silhouette — off while air rays are on; (3) near
  air and ground knew nothing of a mountain more than ~600 m away — the near volumetric fog is dimmed by the
  sun-shadow map while the camera stands in a mountain's shadow, and terrain tiles cast shadows to level 3 (~3 km;
  the setting re-lays the tiles). Valley at 09:12 with the sun behind the mountain: before, glowing through it; now the
  valley, its air and the ground are in the mountain's shadow (`artifacts/rays/m2-air-rays-mountain-blocks-the-sun.jpg`).
* **Map 512² over 20 km** (39 m cells; heights ~0.5 s, shadows ~0.1 s on a worker thread). Water surfaces count as
  the ground (a sea floor's ridges were taken for land).
* **Scenes**: Tom's mountain world puts the cloud deck (~1,500 m above the sea) at valley height or below his
  1,900–3,800 m terrain, so most views there look through or over cloud. `--ray-vantage` (and `=edge`: the sun at a
  ridge line) found, in `patch32`, a lake below a cliff at sunrise (05:24, sun ~10°, 35 % cloud): benchmark scene
  **`air-cliff`**. There the pass shows a lit haze shaft past the cliff's edge with the cliff's shadow beside it
  instead of the glow smeared over the rock (`artifacts/rays/m2-air-rays-cliff-vs-reference.jpg`, beside Tom's
  reference 2). Still one soft shaft rather than many sharp ones.
* **Cost** (suite `airrays`, RTX 3080, high, 1920×1080, air-cliff): GPU 10.86 ms off; low 11.18 (+0.3), medium
  11.57 (+0.7), high 12.13 (+1.3), the farther terrain shadows included.
* The pass draws after the clouds in front of the land (they had covered it). Developer: `--ray-dev=airsun,
  airskyglow` added.

## D150 — Air rays sharper and stronger, closer to Tom's references (2026-10-19)
Tom: "go for sharper and stronger shafts, closer to my references, even if less physically exact".
* **Lanes along ridge shadows**: a ridge's real skyline has teeth, trees and notches the 39 m map cannot hold, so the
  shadow edge is moved up and down (±150 m) by two octaves of value noise that stay constant along the sun's direction
  (coordinates across the light, in world metres: the lanes stay put when the scene origin moves). Each ridge casts a
  comb of parallel lanes, ~70 m wide, into the haze near the edge of its shadow. Edge softness 25 → 8 m.
* **Stronger**: a broad glow of sunlit haze toward the sun (pow 3, 0.6), shadowed haze darkened more (shade 0.6 →
  0.85), more light from the side (0.5 → 0.8), gain 1 → 2.2. The sky's glow follows the same lit share.
* Captures at `air-cliff` (sun ~10° behind a cliff over a lake), facing the sun and turned 34° left, off / new
  default / strong (gain 3.5), beside Tom's two references: `artifacts/rays/m2-air-rays-sharper-vs-references.jpg`.
  A fan of light lanes from behind the cliff with dark lanes between; the rock itself no longer glows. Still softer and
  fewer than reference 1's cloud-gap shafts (the cloud shadows get no lanes yet).
* Developer: `--ray-dev=airnoise,airlane,airedge,airglow`. A shader input named `edge` clashed with a local variable
  (SHADER ERROR caught in the log; renamed `shadow_edge`).

## D151 — The sun blinding under the trees (forest rays); Tom's milky mountain dumps are the cloud deck (2026-10-19)
Tom on build 80: "in the forest the sun is so bright, blinding; above the canopy it is normal, I can see its disc".
* Reproduced in `patch32` forest (winter noon, sun ~22°, first person facing it): with *Forest rays* A or A2 (0.85 or
  0.75) the sun and the crowns round it blow out to white; forest rays off and above the canopy (forest rays fade out
  12–30 m above the ground) the sun is normal. Cause: the extra sunlight in the forest air (A ×2.8, A2 ×5–8)
  scatters forward, so straight toward the sun it piles up into a white glare.
* New setting **Forest rays: sun glare** (`fx.forest_sun_glare`): *build 80 (full glare)* or **softened** (default): the
  extra light eases off as the view turns toward the sun (smoothstep over 14–46° from it, to 20 % looking straight at
  it), so shafts beside and across the view keep their strength
  (`artifacts/rays/m2-forest-sun-glare.jpg`). A fix of a reported glare; build 80's look stays selectable.
* His dumps 025558/025615 (milky white, 17–23 m above a slope at 2,200 m) are the cloud deck at that height, not the
  forest rays: identical with A2, A or no forest rays.
* Noted: his settings file now has Distance haze 0 and God ray contrast 0 (set by him after the dumps; tests never save).

## D152 — Rays by the weather: an air load drives every ray effect (draft) (2026-10-19)
Tom: shafts "are not always present in real life, some requirements need to be met first; I don't need them all the
time, only where weather effects are met for them to naturally show up".
* **Air load** (Atmosphere, 0 crisp … 1 heavy): **moisture** = humid place (biome mist, water nearby, forest canopy,
  less in dry climates by the climate's rain) × (a morning haze after sunrise burning off toward midday, a little before
  sunset) + wetness after rain, kept by calm air and cleared by wind; **dust** = dry climate (< ~600 mm/yr) × wind,
  none on wet ground. Eased over ~20 s in play. In debug dumps (`Air load …`) and capture logs (`AIR_STATE`).
* New setting **Rays and haze** (`fx.ray_weather`): *always (build 81)* (default until Tom picks) or *by the weather
  (draft)*: forest air density ×0.1–1.4 and its sunlight ×0.3–1.2, rays-in-open-air haze from the air load (not from
  the Distance haze setting, which keeps fading the distance), the near volumetric fog everywhere ×0.25–3.5 (so rocks
  and single trees cut shafts in loaded air), dust warming the fog's colour.
* Captures, Tom's current settings, each place both modes (`artifacts/rays/m2-rays-by-weather.jpg`): forest at a dry
  windy noon (load 0.08) — *always* hazy with shafts, *by the weather* crisp with a blue sky through the crowns; cliff
  lake at dawn (0.21) and after rain (0.91) — strong shafts past the cliff by the weather; Tom's rock pillar (dump
  034332) calm dry noon 0.01 (crisp either way), windy 0.79 (dust haze), after rain 0.71. The pillar casts no clear
  lane even in loaded air (thin shadow, sun high and off to its side): open.

## D153 — Stronger haze after rain; a Rays strength slider (2026-10-19)
Tom on build 82: "shafts show up after rain but they are very weak; but there are beautiful moments like my last
dump" (100445: alpine ridges at 3,060 m, half-dried ground, wetness 0.42, layered shafts through the valley haze).
* The after-rain moisture was 0.7 × wetness, and a dry climate (284 mm/yr there) adds little else: load 0.31. Now
  0.95 × √wetness (wet ground steams whatever the climate): his dump 0.31 → 0.63, the cliff lake half-dried
  (wetness 0.4) 0.46 → 0.75. More haze, more contrast in the lanes (`artifacts/rays/m2-after-rain-stronger.jpg`).
  Part of the *by the weather* draft (developer: `--ray-dev=airwetk,airwetp`; 0.7 and 1 give build 82).
* New slider **Rays strength** (`fx.ray_strength`, 0.5–2.5, 1 = build 82): the forest rays' extra sunlight and the
  rays in open air; at 2 his dump's shafts become bright, separate lanes. Tom sets it by eye while playing.
* (His running build 82 wrote its own autosave at 10:06:44 during these captures; none of the test runs saved.)

## D154 — Noor's notes: contrast from the environment (draft); capture windows take no input (2026-10-19)
Noor (through Tom): shaded mountain slopes should keep some darkness in haze (not black); stronger separation of the
mountain layers (dark foreground, softening middle, dissolving far); sunlight selective, shafts in a misty valley with
darker neighbours; **no global contrast** — from the relation of scattering, sunlight, ambient and terrain shadows.
* New setting **Light and shadow in the haze** (`fx.atmo_contrast`): *build 82* (default) or *environment contrast
  (draft)*. With it:
  * **Far mountain shadows on the ground**: the terrain shader moved unchanged into `TerrainBody.gdshaderinc`
    (`Terrain.gdshader` includes it: build 82's terrain is the same code); `TerrainAirShadow.gdshader` adds a `light()`
    (Godot's Burley diffuse and GGX specular) whose sun is dimmed where the air map (now also a global shader input,
    `air_map`/`air_frame`, built whenever this is on) says a mountain hides it, beyond ~350–700 m where the shadow map is
    sharper; 70 % of the sun (`--ray-dev=farshadow`), the sky light untouched. Swapped in place on the one terrain material.
  * **The pass carries the near haze itself** (rays in open air must be on): shaped by height (falling to a third over
    1,150 m) and thick close above the ground (valleys ×6), lit by the sky everywhere and by the sun only where it
    reaches, out to ~10 km; Godot's even fog keeps 60 % and the far distance. The sky's light in that haze is Godot's
    fog light mixed toward the sky's horizon colour by the aerial perspective (plain fog light made the shaded far
    ridges a dark violet band).
* Captures (`artifacts/rays/m2-noor-environment-contrast.jpg`): Tom's mountain dump 100445 — deeper, bluer layers that
  separate, a darker foreground, more distinct shafts; cliff lake after rain — the cliff face and shore keep their
  form; low sun across the ranges — a little more ridge separation. The far ground shadows show little in these views
  (heavy haze); their effect is mostly the light falling between ranges.
* Found on the way: Tom played his build 82 while captures ran; a capture window that got focus took his mouse (turned
  the camera) and his R (lit a torch). Screenshot runs now ignore input and their window never takes focus
  (`WindowFlags.NoFocus`). His game also rewrote his settings (dropping keys it does not know): not the tests.

## D155 — Play from a dump's place; "Go to" launchers for the test spots (2026-10-19)
Tom could not find the places of his screenshots again to compare. The game's teleport only knows landmarks and map
clicks, and `--at`/`--view`/`--fly-height` were used only by screenshot and test runs: a play session from a dump's
Reproduce line started at the world's start. Now a play session (no screenshot, test or benchmark arguments) starts once
at `--at` with `--view` and `--fly-height` (log `PLAY_AT`; checked: dump 100445's place, 3,062 m, view and 12:12).
Each build folder gets **"Go to - … .cmd"** launchers beside `JOIN.cmd`: the test spots' world, place, view, time and
weather (`time.*`, `sky.clouds`, `sky.cloud_speed`, `sky.sea_state`, `--wet`, `--hour`), not Tom's graphics settings,
which stay his (and `--set` is never saved): his mountain dump 100445, the same at a low sun, his rock pillar 034332,
and the cliff lake in the test world.

## D156 — The atmosphere's look choices stay player settings (2026-10-19)
Tom, after build 84: "I'll leave some of the options for players so they can set up their game how they like, because
it's hard to decide." Extends D142 (heavy effects stay selectable) to look choices that are a matter of taste:
*Forest rays* (and A2's *forward scattering*, *sun glare*), *Rays in open air*, *Rays and haze* (always / by the
weather), *Light and shadow in the haze*, *Rays strength*. They are not removed when M2 is closed; Tom picks good
defaults, and options still named after builds ("build 82", "always (build 81)") get player-facing names before release.
Pure A/B comparison switches may still go once Tom picks. The final strengths are best set after M3 (clouds), which
changes the light under the clouds and the cloud-gap shafts.

## D157 — Settings presets: built-in and the player's own, named (2026-10-19)
Tom: "players can choose from one premade, or make their own, save them, and name them so they can load them later"
(with D156: the look choices stay settings, so presets make them manageable). Settings tab, top row: **Preset** list
(Low, Medium, High, Ultra, then the player's own marked "yours"), *Load*, *Delete*, a name and *Save as* (the same
name replaces it). A preset covers how the game looks and runs: Detail, View distance, Lighting and effects, Sky,
Camera and performance and the Display section's render scale, V-Sync and frame limit — not the world everyone shares
(time, weather, simulation, sky.clouds/cloud_speed/sea_state: the host's in multiplayer), the interface, the window or
audio. Built-ins are the benchmark's quality profiles (`Content/benchmarks.json`, one source): every covered setting
to its default, then the profile's values. The player's presets are `%APPDATA%\Thornwake\presets\<name>.cfg` with every
covered setting; a setting newer than a preset keeps its value. `SettingPresets.cs`; `--presets-test` (headless, in a
scratch folder, Tom's settings never written): save, change, load back, Low, world settings untouched, delete — pass.
Look presets (e.g. "Cinematic", "Natural" for the rays and haze) can join the built-ins once Tom picks their contents.

## D158 — A UI kit from Tom's mockup, made by Codex (2026-10-19)
Tom shared a UI mockup (main menu, settings, new world, inventory, crafting, character, HUD bars, compass, minimap,
quests, item tooltip, discovery banner) and asked for a prompt so Codex can make the elements for a new UI; the current
menus are placeholders, and the game will use two or three fonts. `docs/UI_KIT_CODEX_PROMPT.md`: separate, reusable,
text-free parts (9-slice frames and panels, buttons and tabs in all states, form controls, slots, HUD pieces, pixel-art
icons for every game item, building category, stat, window and weather, the logo with a compass-rose O, two or three
free-to-ship fonts), 1× and @2x PNGs under `Assets/UI/`, a manifest with slice margins and target Godot controls,
preview sheets for Tom; a style tile first, for Tom's approval. Codex adds assets only (no game code). Afterwards
Claude builds a Godot Theme from the manifest and rebuilds the windows. The mockup goes to
`ArtKit/References/UI/ui_mockup_01.png` (Tom saves it; it reached Claude only as a chat image).
Update: Tom's Codex (through Ollama) has no access to the project folder, so the prompt has it work in its own folder
and deliver one `ThornwakeUI/` folder laid out like the project (copied in as it is), with the mockup at
`reference/ui_mockup_01.png` there; and, being a text model, it may draw the parts with code (SVG or Python/Pillow
scripts, kept so the parts can be regenerated).

## D159 — M3 starts: the cloud baseline (2026-10-19)
Tom: "let's continue working on Atmosphere 2.0". M2 is closed for now (HANDOFF item 3); M3, the new cloud model, is
next (Tom's asks: more detailed, more varied clouds and movement; the deck at valley height in mountain worlds).
* Suite **`clouds`** (8 scenes, Ultra profile = cloud renderer v2): close cumulus (flying 1,250 m over the plains),
  a cloud at a summit and the deck from Tom's ridge (his own world `mountains42`: Mountain kingdoms, seed 42, now a
  benchmark world), the horizon at noon and at sunset, broken cover looking up, a storm deck, a 10 s turn. New scene
  option `"clouds": [cumulus, storm, mackerel, lens]` forces the cloud types (as `--clouds`). Cameras 25 m up on the
  plains (grass and a trunk blocked the first takes).
* **Baseline findings** (`artifacts/m3-clouds-baseline-build84.jpg`): soft, smeared shapes (wind streaking) and a
  flat featureless base from below; **stacked horizontal slices** at the horizon (turn, sunset); white specks in the
  noon sky (mackerel); a thin, wispy storm deck; in Tom's world the deck sits 1,500 m above the sea whatever the land,
  so from a 3,060 m ridge the camera is inside the cumulus towers and from the summit the peaks stand in grey haze
  with the deck far below. **Cost**: GPU 45.7 ms at the horizon at noon and 45.6 ms under the storm (21 fps on a
  3080), 31 ms at sunset, 10–22 ms elsewhere — the march toward the horizon is the expensive part.
* Tom's office-PC dumps 115949 / 120402 (M3's acceptance shots, D87) are not on this PC: asked for.

## D160 — Clouds "locked in a box": a rounded shape draft (2026-10-19)
Tom on the baseline (D159): "really flat and sharply cut off on the bottom and on top of the clouds … like the clouds
are locked in a box"; he follows the recommended order (shape and deck first, then detail and movement).
* Cause (`vdens`, SkyCommon.gdshaderinc): every cloud's height comes from the cloud map's mass, which saturates at 1
  inside most clouds, so nearly all end at the same ceiling; the dome rounding left full density up to it (threshold
  0.95), so the tops were cut flat; the base is one height everywhere with density switched on within 6 % of the
  cloud's height.
* New setting **Sky → Cloud shape** (`sky.cloud_shape`): *build 84* (default) or *rounded (draft)*: each cloud its own
  height (broad noise moving with the clouds, ×0.55–1.35), domes that close before the ceiling (threshold 1.08) with
  a top roughened by the billow noise, bases a few hundred metres apart from cloud to cloud and lumpy (±150 m and
  ±70 m), a softer onset (10 %); the volume's bounds grow with it (×1.35 + 200 m up, 250 m down).
* A/B stills (`artifacts/m3-cloud-shape-rounded.jpg`): separate rounded masses of different heights, undersides
  curving up at their edges, no slabs; but less cloud (more blue sky) and softer, puffier shapes. To tune after Tom's
  look: cloud mass, billow sharpness. Same cost (the turn 19.6 ms, the noon horizon 45 ms both ways).

## D161 — Rounded clouds v2; the cloud base above the land; the mackerel dashes (2026-10-19)
Tom: "the rounded shape is the right direction. Add back some cloud mass and sharper billows, then do the deck height
and the horizon artifacts."
* **Rounded v2** (still *Sky → Cloud shape → rounded*): mass ×1.5 and heights ×0.9–1.4 (fewer low clouds), domes close
  at a threshold of 1.03, sharper billows from a second, finer cauliflower octave within ~4 km. The first try (a
  harder base curve and a stronger erosion) took away more cloud than it added and opened blue streaks in the storm
  deck: dropped. The rounding now applies to heaped clouds only (fading out from 60 % to 85 % cover and with a storm),
  and so does the taller volume — with the same number of steps a taller volume reached less far and the far storm deck
  came out in streaks. Storm: identical to build 84; noon and the turn: separate rounded cumulus with flat-ish bases;
  sunset: still less cloud than build 84 (open). `artifacts/m3-cloud-shape-and-base-v2.jpg`.
* **Sky → Cloud base** (`sky.cloud_base`): *above the sea (build 84)* (default) or *above the land (draft)*: 1.5 km
  plus 0.9 × the region's mean ground (9 × 9 samples over 20 km, every 2 s, eased over ~20 s); the light beams, the
  rain curtains and the air rays follow. In Tom's world near his ridge the region averages 1,613 m: base 2,952 m instead
  of 1,500 m. His two high spots (2,540 and 3,060 m) sit at that base, so they show grey cloud either way; from a valley
  (1,900 m) the difference is small at 55 % cover. Found on the way: `MacroHeight` returned NaN there (the first try
  never moved the base); `Sample` is used.
* **Mackerel dashes**: the sky's half-resolution pass aliased the mackerel cells into rows of white dashes; with the
  rounded shape the pattern fades to its average three times sooner (`ct_mackerel_f`).
* Dumps show `cloud base … m above the sea, region … m`. New capture scene `cloud-valley-peaks`.

## D162 — "Everything so light, blown out": the Ultra preset's look values; fast bands in the fog (2026-10-19)
Tom on build 85 (dump 171745, badlands at 10:46): "everything is so light, it is blown out everywhere"; and "in the
fog, bands in the light … like gusts of wind moving really fast".
* Rebuilt from his dump with one thing changed at a time (`artifacts/blown-out-dump-171745.jpg`): two causes. (1) He
  had loaded the built-in **Ultra** preset (D157); the built-ins are the benchmark's profiles, and Ultra was Tom's old
  dense-forest test with look values (Distance haze 1.95, Glow 1.5, Sun shafts 3, God ray contrast 0.9, Light beams
  4, field of view 50). (2) *Rays strength* 2.5: a bright haze toward the sun. Either back to normal clears most of
  it, both together the view is clear (the rest is the badlands' dusty biome mood).
* **Fix**: built-in presets set only quality and performance settings — the keys the profiles name minus a look list
  (haze, glow, sun shafts, god ray contrast, light beams, field of view, exposure, saturation) — each from the chosen
  profile or its default; nothing else is reset. The player's own presets still restore all they saved.
  `--presets-test` checks that Ultra leaves the haze alone. The benchmark keeps using the full profiles.
* **Fast bands**: the air rays and light beams passes moved their dither every frame (for TAA to average). Tom plays
  with SMAA, so the pattern crawled through the lit haze. Now it only moves with TAA or FSR 2 (global `ray_temporal`),
  as the clouds already did. (By reading the code; Tom to confirm in play.)
* Tom's own settings still hold Ultra's look values and Rays strength 2.5: he resets them (Lighting and effects).

## D163 — Waves moving like the wind: the gust bands on grass get a slider (2026-10-19)
Tom on build 86 (dump 174038, open grassland after rain, 16 m up, wind 4 m/s, gusty): "this still kind of comes in
waves, it's moving like the wind; is it moving the fog?". Four frames ~3 s apart from his dump: what moves is the
grass (sway) and, on the ground, the gust sheen from round 27 (Tom then: grass should "sway in waves across the
terrain"): gusts carried downwind at the wind's speed brighten the grass by ~7 % where they pass — lighter bands
sweeping over a meadow, which from above read like moving fog. The cloud shadows also drift with the wind. The fog
itself (mist patches) drifts at a tenth of that.
* New setting **Wind waves on grass** (`fx.wind_waves`, 0–2, 1 = build 86) scales the sheen (global `wind_waves`, the
  terrain shader); the plants still sway. Not proven to be what Tom saw (the frame differences are dominated by the
  swaying grass); if it is not, the next suspect is the cloud shadows (*Sky → Cloud shadows*).
* Tom also: "it's really hard to decide on the settings" — proposed: a few named look presets for the atmosphere.

## D164 — Look presets for the atmosphere: Clear, Natural, Atmospheric, Dramatic (2026-10-19)
Tom: "it's really hard to decide on the settings … make 3–4 named look presets (clear, natural, atmospheric,
dramatic), show me captures of each, then a build". Data in `Content/look_presets.json` (editable without code); in
the Settings tab's preset list after Low–Ultra as "Look: …"; they set only the atmosphere's look (haze, glow, sun
shafts, god ray contrast, light beams, forest rays and their scattering and glare, rays in open air, rays and haze,
light and shadow in the haze, rays strength, ground fog, wind waves, saturation), never quality or performance.
* **Clear**: little haze, no air rays, forest rays by the weather. **Natural**: everything by the weather, Noor's
  environment contrast, medium air rays. **Atmospheric**: hazier, rays always, high air rays, rays strength 1.4.
  **Dramatic**: strong shafts and glow (rays strength 1.8, sun shafts 1.6, god ray contrast 0.7), saturation 1.15.
  A first proposal (artistic): Tom judges from `artifacts/look-presets.jpg` (cliff lake at dawn after rain, forest
  at 06:48 facing the sun, his ridges at 08:48) and in play.
* `--presets-test` also checks the four look presets and that they leave quality alone.
* **Found**: on Tom's ridge (3,062 m, his dump 100445 at 08:48) with *rays in open air* off, *volumetric v2* clouds
  paint an even blue wall over the whole view (v1 clouds: the land shows; air rays on: the land shows). So Clear shows
  it there, and so would anyone with air rays off at that height: an M3 bug, next to fix
  (`artifacts/v2-blue-wall-ridge.jpg`). Clear first had *Ground fog: valleys* (not the cause; now valleys + patches).

## D165 — The "blue wall" on the ridge is the cloud sea; air rays paint the hidden land over clouds (2026-10-19)
Tom: "fix the blue wall from the v2 clouds high in the mountains". On his ridge (3,062 m, dump 100445 at 08:48, cloud
cover 0.7, Clear look = air rays off) the whole view is an even blue-grey.
* Isolated: no cloud cover → the land shows; sun shafts, light beams, volumetric fog → no change. With 70 % cover the
  deck lies between ~1,500 m and 3,000+ m, the camera just above it: looking down at a low winter sun (11°) the view
  is the top of a cloud sea in shade. That is the clouds working as built.
* **The real fault is the air rays pass** (D148–D150): it marches to the land's depth, but the clouds drawn in front
  of the land (CloudsNear) are not in the depth buffer and the pass draws after them (D149 moved it there because the
  deck at valley height "covered" it), so it paints its haze and shafts from the hidden land over the clouds — the land
  seemed to show "with air rays on". Tom's admired dump 100445 (12:12, same ridge, cover 0.7) was largely this.
  Decision for Tom: draw the air pass before the clouds (clouds hide what is behind them, rays only in clear air) or
  keep the painted-over look.
* Also, under *Cloud base → above the land*: mountains catch cloud by how far they rise above the region's mean
  ground, not above the sea (global `cloud_region`): in a high country every cell over 2,200 m was a cloud bank.
  From the ridge this made the sea of cloud a little greyer, not open (the cover itself is the main thing there).

## D166 — Clouds hide the air rays (2026-10-19)
Tom: "make it correct: draw the air rays before the clouds so clouds hide what is behind them. Keep the old way as an
option." New setting **Rays and clouds** (`fx.rays_clouds`): *clouds hide the rays* (default, render priority 98, before
the clouds in front of the land at 99) or *rays over clouds (build 87)* (101). Captures (`artifacts/rays-and-clouds.jpg`,
Natural look): the cliff lake in clear air is unchanged; Tom's ridge at 08:48 and his 10:04 view now show the cloud sea
below him instead of the land painted over it. **Next M3 problem shown by it**: from above, the cloud sea is a flat,
even blue-grey — no billowed tops, no sunlit sides, no texture.

## D167 — Mountains shade the clouds (draft, off); why the view down from the ridge is flat (2026-10-19)
Tom: "draft mountains casting shadows and shafts across the cloud sea, with lit cloud tops". Also: "the rays depend on
the time of day; around 7 am it looks okay, at least in the forest" — by design (morning moisture, a low sun, A2 easing
above a 30° sun); *Rays and haze → always* or the Atmospheric / Dramatic look give rays at any hour.
* **Draft** *Sky → Mountains shade the clouds* (`sky.cloud_terrain_shadow`, default off): the cloud march reads the air
  map's sun-shadow heights (global `cloud_air`; the map is built for it too), and a cloud point in a mountain's shadow
  loses the sun's direct light (the sky's stays).
* **No visible effect on Tom's ridge** (08:48, cover 0.7; `--cloud-split-test=3`): the clouds drawn in front of the land
  are ~80 % opaque there and even, with no lit tops for shadows to fall on; and under them Godot's distance fog,
  thickened by the cloud cover (×1 → ×4 with overcast, ~×2 here) and blind to height, turns land 5–10 km below a
  3 km viewpoint into the same blue-grey (the land returns with no cloud cover). Real haze thins with height.
* So the order for M3: (1) height-aware distance haze (clear above, hazy in the valleys — the air pass's own haze
  already does this within 10 km, D154), (2) the cloud sea's own structure from above (lit tops, gaps), then (3)
  mountain shadows on it (this draft). Cost of the draft not measured (Tom's game shared the GPU).

## D168 — Height-aware distance haze (draft); the ridge's flat view is the cloud veil (2026-10-19)
Tom: "make the distance haze height-aware (clear up high, hazy in the valleys) as a switchable draft". New setting
**Haze and height** (`fx.height_haze`): *build 88* (default) or *height-aware (draft)*: Godot's distance fog thins with the
camera's height over the region's ground (×e^(−(h−200 m)/1,400 m), at least a quarter); the air pass's own haze is
already shaped per ray within ~10 km (D154). Captures on his ridge at 08:48 (`artifacts/ridge-height-haze.jpg`,
Natural look): with no clouds the view is the one he liked — shafts past the peaks, layered haze, far ranges — and
height-aware makes the far ranges slightly crisper; the cliff lake (low down) is unchanged. **Correction to D167**: with
70 % cover the flat blue-grey is the clouds in front of the land — an even veil about 80 % opaque instead of a broken
cloud sea with gaps and tops — not the distance fog. Next in M3: the cloud field seen from above (gaps, tops, light).

## D169 — Cloud sea under the high ridges (draft); the ridge stood in the bottom of the layer (2026-10-19)
Tom: "work on the cloud sea seen from above next: gaps, lit tops and light through it, as a switchable draft". First the
cause, which corrects D167/D168 again: on his ridge (camera ~3,060 m) the base over the land (D165) was 2,952 m and the
clouds 1–2 km thick, so the camera stood in the bottom of the layer: every view down crossed the clouds' underside, an
even blue-grey (the reference look's base colour). The same clouds seen from 2.3 km higher already had lit tops and gaps.
New setting **Cloud sea** (`sky.cloud_sea`, Sky): *build 88* (default) or *under the high ridges (draft)*, with Cloud base
above the land and volumetric v2. In high country (region's mean ground 0.8–1.5 km and up, eased in) the base comes down
to ~350 m over the region's ground (at least 1,500 m above the sea; lowlands unchanged, the cliff lake identical) and the
layer is thin: 200–700 m of stratocumulus, no towers, land caps 0.4× as tall, its top in lumps ~0.4–1 km across (two
noise scales: one alone looked like crumpled paper, none like a snowfield), and the map's edge not widened, so gaps
open onto the valleys. Storms keep their thick deck. Rain curtains and the air pass's cloud shadows follow the lower
base (shafts under the gaps, not yet checked in a capture). Fix in D167's draft: cloud in a mountain's shadow was lit by
the sky alone, a saturated sky blue; now grey, as cloud lit by the sunlit cloud around it. Captures:
`artifacts/ridge-cloud-sea.jpg`. Cost: looking down onto the sea ~44–53 FPS where build 88 showed 53–60 (capped) on Tom's
PC: rays now cross a broken layer instead of stopping in an opaque one.

## D170 — The fast fog waves: the air rays' lanes turned about the world's centre (2026-10-19)
Tom on build 89 (dumps 194609, swamp at 11:15, and 194902, sunrise 3°, wind 0): "these weird fog waves … so fast … not
waves on grass, it's something in the air"; then "I think these are the rays from the sun … the sun is moving". He was
right. The rays in open air roughen each shadow edge into lanes ~70 m wide (D150), placed by the noise of
(world position · two directions across the sun). The world position there is ~230 km from the world's centre, so a
tiny turn of the sun (the clock runs: a 160-minute day) moved the noise by 230 km × the angle: the whole comb swept
through the haze at ~1–3 lane widths a second, faster at sunrise and the farther from the centre. Captures never
showed it: the clock stands still in a capture.
* **Fix**: the lanes turn about a point near the player (the air map's centre, which moves after ~2.5 km); when it
  moves an offset takes up the difference, so the lanes stay where they are (`Atmosphere.UpdateLanePivot`). Far haze
  10 km away now turns at a few metres a second, as real shafts follow the sun. Setting **Ray lanes**
  (`fx.ray_lanes`): *steady* (default) or *build 89 (fast waves)*.
* Test: `--shot-clock` lets the clock run in a capture; with `--extra-yaws=0,0,… --extra-every=0.25` a burst of the
  same view. At his sunrise dump the haze changed ~3× more frame to frame with build 89's lanes than with steady ones,
  which change no more than with the clock stopped (`artifacts/fast-fog-waves.jpg`).
* (D162's dither fix and D163's grass slider were other causes of moving bands; *Wind waves on grass* at 1.9 in his
  settings still brightens the grass in gusts, not the air.)

## D171 — The cloud sea from below: fog and a grey ceiling, no gaps or shafts yet (2026-10-19)
Tom: "this looks good, what's next?" → the cloud sea (D169) seen from the valleys, before any change. Valleys found with
the new probe `--lows=<profile>,<seed>,<x>,<z>,<radius>` (Tests/WorldGen): one 2.4 km from his ridge (floor ~1,690 m,
region 1,489 m, base 1,840 m) and a basin 8.5 km away (~880 m). Captures at 08:00, 12:12 and after rain, his current
settings, `artifacts/valley-under-cloud-sea.jpg`:
* Next to the ridge the camera sits in the layer's lumpy bottom (the base comes down a few hundred metres toward the
  land): flat grey fog, the slopes as silhouettes; at 08:00 a dark murk. Build 88 there: a clear valley under a high
  deck.
* In the basin 1 km lower: a flat grey ceiling; no cloud underside structure, no gaps, no shafts through them (the air
  pass's cloud shadows read the flat cloud map, not the sea's lumps and gaps).
* Realistic for an inversion day (grey below, sun above), but not Tom's "light through it". How valleys under the sea
  should look is his call (asked).

## D172 — Cloud sea broken from below (draft) (2026-10-19)
Tom chose (D171) "broken from below, with gaps I can see up through and sunlit shafts", the closed grey day kept for
high cover. Third option of *Sky → Cloud sea*: **broken from below (draft)** (`sky.cloud_sea` = 2; 1 = build 89).
* **Clear of the ground near you**: the sea's clouds thin out over the last ~60–320 m above the ground (the air map's
  heights, 20 km around), but only within ~3–6 km of the camera and only while it is below the sea's base. Everywhere
  (first try) it emptied every valley the sea filled: from the ridge only scattered clouds were left. So from above the
  sea still fills the valleys; in a valley you stand under it; climbing a slope into it, the clouds come down around you.
  (A view that depends on where you stand: two players at different heights see the valley differently.)
* **Holes between the cells** (~1–2 km, through the layer): from below the deck was an even, ~opaque grey even with
  build 88's clouds — 70 % *cover* fills most of the sky. Hole size 0.5 of a 2D noise (0.3 cut almost nothing, 0.6 a
  mostly blue sky; `--ray-dev=seahole=` as the FIRST argument, before the --set ones), fewer from 72 % cover, none from
  90 %: a closed, grey day. The full deck's thick/thin patches are kept mostly off for the thin layer (at 90 % they had
  opened one big hole).
* **Shafts**: under the sea the air pass's cloud shadow takes 95 % of the sun (`sea_shade`), so light in the haze comes
  through the gaps; in the captures no distinct shafts show yet (dry valley, noon) — next to look at.
* `terrain_shade`: *Mountains shade the clouds* now has its own switch in the shader (the map is also read for the
  clearance). Captures `artifacts/cloud-sea-broken.jpg`: valley at noon (build 89 fog vs broken sky), 08:00, after rain,
  90 % (closed), the ridge from above. Rough cost from the HUD in captures: ~37–40 FPS looking up from the valley where
  build 89 showed ~45–47 (more cloud detail visible, fewer rays stop early). Known: hole edges stand as vertical curtains.

## D173 — Light through the cloud sea's gaps: in place, still subtle (2026-10-19)
Tom: "work on the sunlit shafts coming down through the gaps first, then make a build". Why none showed (D172): the
air pass shades the haze with the flat 2D cloud map, which has no holes — under the sea 95 % of the sun was gone
everywhere. Now, with *Cloud sea → broken from below*:
* the air pass reads the same hole noise as the clouds (`sea_open`, the cloud noise texture), so the haze is lit
  where the sky shows through — confirmed in its debug view (`--ray-dev=airdebug=1`): bands of sunlit air under the
  holes where build 89 was uniform;
* the light's edge is crisper and ragged by the lanes' noise (constant along the light: a comb of rays);
* the holes' sides in the clouds are rounded with height and ragged (they stood as straight vertical walls);
* under the sea the valley air is damper (air moisture at least 0.35 × the sea's strength while the camera is below
  its base; `--ray-dev=seamoist=`): more haze to light.
* **Result, honestly**: the light follows the gaps, but in the captured valleys (`artifacts/cloud-sea-shafts.jpg`)
  shafts are subtle — a valley 2 km wide with the clouds 200–300 m overhead has little air to light along a view, and
  in the basin 1 km lower the morning shafts come mostly from the terrain. Tom's fjord reference looks across km of
  air under a high gap. Next if wanted: stronger contrast of lit vs shaded haze under the sea, and a test spot with a
  wide valley under a higher sea.

## D174 — What the clouds cost; why clouds can look evenly see-through (2026-10-19)
Tom: "let's do this [cloud cost] … sometimes it feels like the clouds are uniformly transparent … especially visible in
the mountains". New suite **cloudcost** (`Content/benchmarks.json` version 2; scenes cloud-sea-valley, cloud-sea-ridge,
swamp-sunrise added): each cloud scene with *Clouds* volumetric v2 / volumetric (v1, sky only) / flat, Tom's own
settings, 1920×1040, RTX 3080. GPU ms (avg); v2 − v1 ≈ the clouds drawn in front of the land (CloudsNear, full
resolution), v1 − flat ≈ the sky's volume (half resolution):
| scene | v2 | v1 | flat | in front of land | sky volume | all clouds |
|---|---|---|---|---|---|---|
| horizon, noon | 27.0 | 24.9 | 20.2 | 2.1 | 4.7 | 6.8 |
| broken, looking up | 19.8 | 16.4 | 11.6 | 3.4 | 4.8 | 8.2 |
| summit | 24.6 | 18.0 | 13.9 | 6.6 | 4.1 | 10.7 |
| Tom's ridge (12:12) | 26.9 | 16.2 | 13.9 | 10.8 | 2.3 | 13.0 |
| valley toward peaks | 19.4 | 15.9 | 12.4 | 3.5 | 3.5 | 7.0 |
| under the broken cloud sea | 38.4 | 21.7 | 19.1 | 16.7 | 2.6 | 19.3 |
| broken cloud sea from the ridge | 21.6 | 14.3 | 11.7 | 7.3 | 2.6 | 9.8 |
| swamp at sunrise | 19.9 | 19.7 | 17.2 | 0.2 | 2.5 | 2.7 |
* The clouds cost 3–19 ms; **the clouds in front of the land are the big part in the mountains** (7–17 ms), the sky's
  volume 2.5–5 ms. (Earlier "~45 ms at noon" was a whole-frame figure, not the clouds alone.) Worst: standing under
  the cloud sea — near-level rays run through the layer for kilometres and use their whole step budget, each step
  with six more toward the sun.
* **See-through clouds** (opacity captures with `--cloud-split-test=3`, swamp at 11:00 and the cloud-summit spot): in the lowlands the clouds are opaque but haze
  veils clouds and sky alike (the same pale colour). In the mountains the camera is often in or at the edge of the
  layer (base over the land, cloud sea, banks on the ridges), and that cloud is thin and even: ~80 % opaque all
  round at a summit, mountains kilometres away as silhouettes. A possible switchable option later: denser cores,
  crisper edges, clear air between (also cheaper).
* Proposed cuts, each switchable and checked by captures: fewer light steps for far samples; a step budget that
  grows faster with distance; faster skipping of empty air; the clouds in front of the land at lower resolution.

## D175 — Cheaper cloud march (cuts 1–3): tried, dropped (2026-10-19)
Tom: "do cuts 1–3 as switchable options, then measure again with the same suite and show me before/after captures".
Draft (never committed; a setting *Cloud drawing → faster*): far samples lit with 4 or 3 longer steps toward the sun
instead of 6 (and once the ray was half / three-quarters covered), steps growing to ×0.01 of the distance past
12–30 km (first try: from 3 km), 2.5× longer strides through empty air.
* First run (A, B per scene): −2 to +3 ms, inside the run-to-run spread (the same scene varied by ±2 ms between the
  cloudcost and cloudfast runs). Second run, A-B-A-B per scene, averaged: summit −2.2 ms, valley toward the peaks −1.7,
  Tom's ridge −1.4, under the cloud sea −0.5 (noise), horizon / broken / sea from the ridge / swamp 0 ± 0.3.
* The look changed (`artifacts/cloud-faster-draft.jpg`): coarser self-shadowing made the sky's cumulus grainy and
  mottled and the ridge's clouds blockier and denser; only the summit (inside thin cloud) was unchanged.
* **Dropped**: 0–2 ms (≤ 15 % of the clouds' cost) for a visible change is not worth a setting. The cost is not in the
  light steps of far samples: it is each density sample itself (map, weather, relief, 3D noise, the cloud sea's
  clearance and holes) times the clouds drawn in front of the land at full resolution (D174: 7–17 ms in the
  mountains). The lever left is cut 4, those clouds at half resolution.

## D176 — See-through clouds in the mountains: the two cloud passes' seam; one pass in the layer (draft) (2026-10-19)
Tom: "sometimes it feels like the clouds are uniformly transparent … especially visible in the mountains" (D174), "let's
try" denser clouds. Two drafts, both off by default (`artifacts/clouds-see-through.jpg`):
* **Cloud body → denser, crisper** (`sky.cloud_body`): thin cloud (density < 0.1) becomes clear air, the rest rises
  steeply to full (smoothstep 0.1–0.45), ~1.6× more opaque per metre. Seen: clouds a little whiter and crisper in the
  valley and from the ridge, the summit view unchanged — and cheaper where thin cloud fills the view (summit 49 → 58 FPS
  on the HUD). It did not fix what Tom saw, because that was not thin cloud:
* **The cause**: at the summit (camera in the layer) the clouds in front of the land are nearly opaque everywhere
  (`--cloud-split-test=3`), yet the far range's outline showed in them. The clouds over the land (CloudsNear, marched to
  the scene) and over the sky (Sky.gdshader, half resolution, its own step budget and veil) differ a little in light
  and haze: their seam draws every mountain's skyline into a cloud that hides the mountain — it reads as see-through.
  With one pass for all clouds (`--cloud-split-test=4`) the outlines vanish; Tom's ridge view is unchanged either way.
* **Clouds around you → one pass in the layer** (`sky.cloud_one_pass`): while the camera is at or above the cloud
  base (150 m margin below it; none under the broken cloud sea, whose clouds keep clear of you) and below ~300 m over
  the layer's top, CloudsNear draws the sky's pixels too and the sky pass skips its volume. Cost only then: summit
  49 → 41 FPS (HUD). First trigger (within 300 m of the layer) also caught the valley under the cloud sea: 38 → 26 FPS
  for no visible change — narrowed. Known: a switch between the two ways when crossing the base (a small pop).
* Tom also asked about **cloud layers** (low / middle / high) and clouds that look "like shaving foam" in some light —
  answered in chat, not changed.

## D177 — "Shaving foam" clouds: two crisper-billow drafts, dropped (2026-10-19)
Tom: "depending on the lighting, sometimes the clouds look bland … lack crispness and details … like shaving foam. Not
always"; "I will rely on your choice". Draft *Cloud detail → crisper billows*, paired captures (bench suite, never
committed):
* Try 1 (light): deeper self-shadow ×1.4, stronger dark-side powder, sky fill ×0.72 with a high sun, the finer billow
  octave out to ~10 km. The clouds went greyer, not crisper (the big noon cumulus lost brightness, no new lumps); only
  Tom's ridge looked a little more defined.
* Try 2 (shape): the finer octave stronger (0.35 → 0.55), a third one (110 m) within 2.5 km, erosion cutting deeper
  (0.52 → 0.62), shading mostly back. Noon and broken cover: no visible change; Tom's ridge: crisper but blockier,
  column-like walls (Tom: "I don't like blocky clouds") — `artifacts/cloud-crisper-draft.jpg`, build 91 left.
* **Dropped.** The smooth faces are not a tuning matter: the billow detail comes from a 64³ noise (its 16-cell octave has
  4 texels per cell) and most of the sky's clouds are drawn at half resolution with a coarser detail level far away.
  A real fix is bigger (finer, sharper detail noise; detail at the sky pass's distances), best aimed at Tom's own
  "foam" moments — his dumps when it happens — and the light/sun angle each time.

## D178 — The grain on Alden in thin cloud: the cloud march's last step ends at the scene (2026-10-19)
Tom (build 92, screenshot at -226426, 85136, 13:59, standing in thin cloud): "what is this grainy pattern on the
character?". The clouds in front of the land march 20 m steps from the camera to the scene; the dither shifted the
whole step grid per pixel and every sample counted a full step. In front of anything nearer than a step (Alden ~5 m,
the slope beside him) a pixel got a full 20 m of cloud or none: a fixed grain (SMAA does not average a dither; TAA
would). Fix (`cloud_march`): segments from t0 to the scene, the last one cut at the scene, one sample per segment at
its dithered point. Not switchable — a bug fix; build 92 (`344ebfe`) is the return point. Captures at his spot
(`artifacts/cloud-grain-fix.png`): grain gone, Alden evenly veiled; Tom's ridge view unchanged (mean difference
0.2 levels of 255, no pixel over 12).

## D179 — Clouds jumped at the cloud base; tall vertical curtains; grain in the sky's clouds (2026-10-20)
Tom (build 93, dumps 235339 / 235532 / 235543): grain in a cloud (SMAA); "TAA fixed it, but … at a certain height the
clouds were uniformly transparent, and a little bit up it jumped immediately".
* **Grain** (dump 235339, SMAA): that cloud is in the sky's half-resolution pass, whose fixed dither shows as 2×2
  speckle; TAA averages it (his other two dumps). *Cloud body → denser* sharpens edges and makes it stronger. Not
  changed yet: options are TAA, or a smoother sampling in the sky pass (to measure).
* **The jump**: camera 40 m below the base (2,133 m) vs 10 m above. Two drafts switched exactly there: *Clouds around
  you → one pass* (on at the base under the broken sea) and the broken sea's clearance near the ground (fades over
  −50…150 m). **Fix**: the one pass is now a weight faded over ~300 m of height around the base (and the top): the sky
  pass keeps (1 − k) of its clouds, CloudsNear adds k of its own over the sky.
* **Tall vertical curtains** (dump 235543): the broken sea's holes were 2D — straight columns through the layer, seen
  from inside as walls. **Fix**: the holes' outline wanders with height (±260 m from a 3D noise ~800 m across); the air
  pass's light through them keeps the flat outline (close enough at the base).
* Rebuilt from both dumps (`artifacts/cloud-jump-curtains-fix.jpg`): no curtains, the two heights alike. Left: a faint
  straight line along the horizon where the two passes blend (bottom right).

## D180 — Straight stripes across the ground: the terrain noise's float precision (2026-10-25)
Tom (build 94, dumps 001338 / 001407, volcanic hills): "this weird texture issue" — straight bands across the ground,
the dark patches cut along them. Found by elimination (debug views with `--debug-draw=1` and the shader's values written
to ALBEDO): not shadows, lighting, geometry (the colour alone had them; lighting alone was even), not the rock textures,
not the UVs (smooth at 2 m). The terrain's value noise `vnoise` at fine scales (×1.7, ×0.93 …) hashes lattice cells up to
~7,000 (UVs folded to 4,096 m): at that size float rounding gives neighbouring cells different values for the same
corner, so the noise — and the bare patches, speckle, puddles and parallax built on it — jumps along straight lines.
The same noise on small coordinates is smooth. **Fix**: `hash` wraps cells to 0–1000; cells below 1000 (the coarser
noises) hash exactly as before; the finer ones repeat every ~600 m (invisible). Bug fix, not switchable; build 94
(`2c512d5`) is the return point (`artifacts/ground-stripes-fix.jpg`).
* Also found: basalt (volcanic rock) is a columns texture and its edges (and sandstone's) do not tile seamlessly —
  not the cause here (flat volcanic ground showed no rock), left as is for now.
* Lesson for captures: `--set=` given before a dump's own `Reproduce:` arguments is overridden by them — put tests after.

## D181 — Long stretched strips across the ground: the 4 km UV fold (2026-10-25)
Tom (dump 133310, x −204,802): "lines of stretched textures … for very long distances". The terrain's UVs were the
world xz folded to 4,096 m **per vertex** (TileBuilder.Fold, float precision far from the origin). The triangle row
across a fold line interpolated from ~4,092 back to 0 and squeezed the whole ground pattern into one strip — at every
multiple of 4,096 m in x and z, across the world (his spot: 2 m from −204,800 = 50 × 4,096); in far tiles (8–32 km wide)
the strip is a whole cell wide. And the ground's patches (not 4 km-periodic) met there in a straight colour seam.
**Fix**: the terrain folds each pixel's own world position — scene xz + the origin folded (global `terrain_fold`,
Atmosphere) — at **65,536 m**: no strips; seams 16× rarer; floats still exact to < 1 cm. Side effect: outside the old
4 km cell the ground's patch layout differs (same look, other places). Bug fix; build 94 (`2c512d5`) is the return
point (`artifacts/ground-fold-strip-fix.jpg`). The mesh UVs are no longer read by the terrain shader.

## D182 — Moonlight with shadows and rays (draft) (2026-10-25)
Tom: "for the volumetric lighting we need to do a similar thing at night, when the moon is shining". The moon was its own
light without shadows, so nothing could cut shafts from it. New setting **Moonlight** (`fx.moon_rays`): *build 94* or
*rays and shadows (draft)*. While the moon is the main light (as the light beams already chose: moon energy ×3 above the
dimmed sun), the shadow-casting sun light takes the moon's direction, colour and energy and the moon light is off; a
sky-only copy of the real sun keeps the sky (LIGHT0) and the clouds get the real sun (`cloud_light`). The forest rays'
amount and A2 boost follow the main light's elevation (`LightElevation`), so they work by moonlight.
* Moonlight is ~6× weaker than daylight and the night exposure barely makes up for it: the shafts existed but were
  invisible. The haze takes more of the moon than the ground does (film-like, not physical): Godot's volumetric fog
  ×2 (`--ray-dev=moonfog=`; ×6 in the first captures, but through Tom's own saved settings — stronger rays, god ray
  contrast — the build's launcher showed a blue wall toward the moon; ×1–3 compared there, ×2 keeps the ridges), the rays in open air ×1.5 (`moonair`; ×3 lit a night valley like dusk, ×8 blew it out).
* Captures (`artifacts/moonlight-rays-draft.jpg`, day 9 00:30, moon ~47° up, Normal night darkness): from Tom's ridge the
  valleys fill with moonlit haze cut by the mountains' shadows and the moon glows in the sky; in a dense forest the
  canopy's moon shadows make it darker than build 94, with no visible shafts yet (a forest needs gaps and mist). With
  Pitch black nights (Tom's) the moon itself is dimmed, so little changes there.
* Debug: captures log `MOON_STATE`. Look choices (how bright, how blue, forest) are Tom's: shown, not tuned further.

## D183 — Moonlight tuned: damp night air, stronger haze under the canopy (2026-10-25)
Tom: "tune the moonlight and then go back to clouds". Why forest shafts barely showed by moonlight (D182): at midnight
the air load was ~0.09 (the weather model makes haze in the morning and after rain), so there was almost nothing for
the moon to light; with a forced mist bank the shafts appeared at once. With *Moonlight → rays and shadows*:
* **Damp nights**: air moisture at least 0.4 × night × calm (× less in dry climates, none in storms) — the ground cools,
  dew and haze form (`--ray-dev=nightdamp=`). Air load at the test forest 0.09 → 0.39; Tom's ridge 0.16.
* **Under a canopy** the haze takes ×(1 + 2 × forest) more moonlight on top of the ×2 (`moonforest`): narrow shafts
  between trees need it; open air keeps ×1.5.
* Captures (`artifacts/moonlight-tuned.jpg`, day 9 00:30, Normal night darkness): the forest facing the moon shows
  silver shafts between the trunks (build 94: black); from Tom's ridge, layered moonlit ranges with shafts through the
  haze (before: one flat blue haze).

## D184 — Cloud grain with SMAA: two samples per step instead of a still dither (2026-10-25)
Back to clouds after the moonlight. Tom's dump 235339 (SMAA): a fixed diagonal grain over thin cloud in the sky. The
cloud march offsets each pixel's ray by a dither (interleaved gradient noise) meant for TAA to average; without TAA it
stays still, and where a cloud edge is sharper than a step a pixel is just in or just out. New setting **Cloud grain
without TAA** (`sky.cloud_smooth`, Sky): *smoothed* (default) or *build 95 (grain)*. Without TAA the march takes no
offset and two density samples per step (¼ and ¾); with TAA nothing changes. First try (a second sample, offset kept):
less grain inside clouds, wisps still speckled. Result (`artifacts/cloud-grain-smaa-fix.jpg`): no grain, no visible
banding, clouds a little crisper; cost on the HUD 60 → 50–57 FPS in those views (one more density sample per cloud
sample). A visual default changed, so the old way is the other option (return point build 95 `c927386`).

## D185 — The overcast "marble" sky was D184's regression; the dither back for thick decks (2026-10-25)
Tom (after build 96's captures of today's layers): "overcast without the marble pattern". The contour-line marble on a
90 % deck came from D184 (build 96): without TAA the march had no per-pixel offset, and a thick deck's long paths banded
into contours (build 95's dithered march: smooth; flat clouds: none). Halving the offset (stratified) left faint
contours. **Fix**: the offset returns with the cover (smoothstep 55–85 %) and the second density sample sits half a step
away, wrapped (full stratification); broken cloud keeps the offset-free ¼ / ¾ that removed Tom's grain. Captures
(`artifacts/overcast-marble-fix.jpg`): overcast ≈ build 95 (its own faint ripples remain), 70 % cover and the grain spot
clean. Lesson: check a cloud change at overcast too.

## D186 — Rain made the night brighter (2026-10-25)
Tom: "when it's raining during the nighttime, it lights up the whole thing. It becomes brighter. I believe it should be the
opposite." Reproduced (badlands, day 4 01:00, mean screen brightness): pitch-black night clear 5.6 → rain 17.5; normal
night 23 → 25. Causes: (1) the storm sky (Sky.gdshader `overcast` / `storm_deck`) had a daylight floor — a lit grey
~10× brighter than the night sky — which also lit the land as sky light; (2) the rain streaks are unshaded, bright white
at night. **Fix**: the rain sky darkens with the real sun's depth (×0.05–0.1 by the moon's phase, from 2° to −10°), and
the streaks take the scene's light (`_daylight`, ×0.35 at night). Now: pitch black rain 5.5, normal rain 11.5 (darker
than clear, as it should be); daytime rain unchanged (`artifacts/night-rain-fix.jpg`). Bug fix; build 96 the return
point. (Captures in rain show FPS 6–7 on the HUD in build 96 too — the capture's forced rain; to check in play.)

## D187 — Cloud layers: dark high layers at night, cirrus and a middle grey sheet (draft) (2026-10-25)
Tom: "softer mackerel at night, visible cirrus, then the middle grey sheet before fronts". Survey of today's layers
(`artifacts/cloud-layers-today.jpg`).
* **Night** (fix, always on): the sky reads its "night" from the light, which is held at −4°, so it stopped at ~0.6 and the
  flat high layers stayed ~40 % daylit — bright mackerel cut-outs on a black sky. `sky_night_k()` from the real sun
  (2° → −10°): mackerel and cirrus go dark and faintly moonlit, mackerel ×0.55 at night.
* **Cloud layers → layered (draft)** (`sky.cloud_layers`): cirrus also in fair weather (edge 0.3 + cover × 0.25, more
  with a front, opacity 0.45–0.65); and a **middle grey sheet** (altostratus, 5 km, flat sampled layer, cheap) from
  ~70 km before a front, thicker on the front's side, grey-blue, the sun a soft patch with no disc.
* Captures (`artifacts/cloud-layers-draft.jpg`, alpine valley, clear air): fair cirrus visible; front at 45 km a pale
  streaky veil over the sky; at 20 km the sky toward the sun dims behind it. In the dusty badlands (strong biome
  mood) both barely show and the sheet read as a pale glare (first try, then made grey). Known: near the horizon the
  sheet's texture stretches into fine horizontal stripes. Look choices are Tom's.

## D188 — Moonlight glowed white in damp air (2026-10-25)
Tom (build 98, dump 135336, taiga at 00:54 after rain, Moonlight draft on, Rays strength 2.45): "way too bright, the glow
shouldn't be like that". Air load 0.79 (wet ground + damp night): the moon's haze boost of D183 (×2, ×6 under a full
canopy) was tuned at ~0.4 and doubled up in denser haze — a white glow round the moon (fog light energy 6.4; the build-94
moonlight 1.0). **Fix**: the moon boosts back off as the air thickens (× 0.4 / air load, 0.25–1, `moonref`) and the canopy
adds ×1, not ×2. His dump: energy 3.1, the moon and clouds visible through a soft glow; the test forest's shafts subtler
than D183, still there (`artifacts/moon-glow-fix.jpg`). Lesson: tune look effects at the weather extremes too.

## D189 — Cloud layers: no aliasing in the grey sheet, cirrus in patches (2026-10-25)
The stripes noted in D187. (1) The grey sheet's texture is now read at a mip level from each pixel's footprint and its
fine octave fades out toward the horizon (it aliased there). (2) Most of the stripes were the cirrus: in layered mode
there is more of it and its streaks lined up as regular parallel bands; now it comes in patches tens of km across with
wisps of varied width (`artifacts/cirrus-patches.jpg`: fair-weather cirrus as natural wisps; with a front the bands are
weaker). Left: faint streaks low in the sky with a front coming, probably the mackerel rows that come with it.

## D190 — Living air: wind wisps and biome particles (draft) (2026-10-25)
Tom: "when there's wind, some kind of trails of wind in the direction around the player, not too often … flying
particles, small and cheap … depending on the biome, dust in the desert or badlands"; Noor's ideas and her reference image
(curving translucent ribbons, leaves carried by the wind). New `AmbientLife` (camera child, two GPU particle systems,
client-side, nothing synced) and setting **Living air** (`fx.ambient_life`): off (default, build 98) / subtle / more.
* **Wind wisps**: up to 14 ribbon trails (RibbonTrailMesh cross, 0.9 s trail) gliding along the wind at its speed, bent by a
  slow broad turbulence; from ~4 m/s, more in gusts, almost none in rain or under a canopy; faint, lit by the daylight.
* **Biome motes** (profiles by biome id): dust (desert, badlands, needle rocks, savanna; needs wind), ash (volcanic, also
  at night), blown snow (arctic, tundra, alpine), spores and midges (swamps), pollen (grassland, jungle, taiga), leaves
  (temperate and ancient forests, in gusts; a leaf-shaped texture, 22 cm). Fewer in rain; most only by day.
* Test flag `--wind=m/s` (fixed speed for captures). First try: motes 4–5 cm (sub-pixel) and the streaks upright
  (billboards ignore the velocity) — fixed with bigger motes and trails. Stills show little (`artifacts/living-air-draft.jpg`):
  the effects are motion; to judge in play. Not yet: dust devils, embers, insects (the backlog).

## D191 — Leaves come in random flurries (2026-10-25)
Tom on build 99: "I like these dust speckles … the leaves are nice, but I don't want it to always be the same amount.
Sometimes they can not be showing up. Kind of random — always there it's a little too distracting." Leaves (forest
biomes) now follow a smooth random "flurry" value over ~20–60 s (three slow sines): leaves about 40 % of the time, quiet
otherwise, each flurry building and fading, stronger in gusts (×1.6 at the peak). Other motes (dust etc.) unchanged.
Burst capture over 96 s at the windy-forest launcher (`artifacts/leaf-flurries.jpg`): leaves at 0, 36 and 48 s, none at
12, 24 and 60–96 s. Wind trails not judged yet (Tom).

## D192 — Colour grading presets (draft) (2026-10-25)
Tom: "start colour grading presets as a setting, and show me captures of each preset" (Noor's list, ideas backlog). New
`ColorGrading`: each preset is a 32³ colour lookup table built in code from a few controls (temperature, tint,
saturation, contrast, lift, gain, split toning of shadows and highlights, greens toward brown) and applied as the
environment's colour correction after tone mapping. Settings **Colour grading** (`fx.grading`): Natural (default, no
table: as before), Cinematic, Fantasy, Dreamy, Rustic, Dark fantasy, Vintage, Vibrant; **Colour grading strength**
(`fx.grading_strength`, 0–1, tables cached per tenth). Colours only, lighting untouched. Captures
(`artifacts/grading-forest.jpg`, `artifacts/grading-ridge.jpg`; the ridge with Tom's own hazy settings). First guesses
at each look: Tom picks and tunes. Not yet: vignette, film grain, custom sliders, grading by weather or biome.

## D193 — "Performance is dropping": the recent drafts measured (2026-10-25)
Tom: "the performance is dropping a little bit, I think, or maybe my PC needs a restart". New suite **perfcheck**, his own
settings, A-B-A-B per scene (horizon, broken cover, summit, swamp sunrise, forest): *Cloud grain without TAA* off/on and
*Living air* + *Cloud layers* + *one pass in the layer* off/on. Differences 0 to 0.6 ms GPU (summit 64 → 62 FPS with the
three drafts), within the run-to-run spread; the grain fix costs nothing for him (he plays with TAA, where it is off).
Not the drafts: to look at if it persists — his Rays strength 2.5 and other look settings, cloud cover above the
suite's 0.35, the moonlight at night, or the PC (a restart). A dump with the FPS when it feels slow would show which.

## D194 — Dust devils (Living air draft) (2026-10-25)
From the backlog (Tom and Noor: "dust devils in the desert or the badlands"). With *Living air* on, in desert, badlands,
needle rocks and savanna, by day, dry, wind below 9 m/s: now and then (every ~25–85 s) a whirling dust column forms
50–160 m away (ahead more often), lives 18–38 s, builds up and fades, drifts with the wind and leans downwind, following
the ground. A particle shader (`DustDevil.gdshader`): 1,400 puffs orbiting the axis, faster low down, the column
2–9 m wide and 22–40 m tall, denser at the base. Test flag `--dust-devil` (one right away, 70 m ahead).
`artifacts/dust-devil.jpg`. A first render was a thin wisp: wider, bigger puffs.

## D195 — Living air accents: embers, fireflies, midge swarms (draft) (2026-10-25)
Tom: "continue with embers and insects". A third small particle system in `AmbientLife` (`AmbientLife.Accents.cs`),
one kind at a time, with Living air on and no rain:
* **Embers** (volcanic, day and night): 160 orange sparks, 9 cm, flickering, drifting up and with the wind, additive glow
  — clear at night, faint by day against bright ground.
* **Fireflies** (calm nights, not in winter; grassland, temperate and ancient forest, swamps, marsh, fen, bayou, jungle):
  70 green-yellow lights, 13 cm, blinking slowly on and off, drifting low around you.
* **Midge swarm** (calm days, not in winter; swamps, marsh, fen, bayou, jungle, grassland): 140 dark specks churning in a
  ~1 m cloud hovering 3.5–7.5 m off, moving to another spot every 20–45 s.
First render: all three sub-pixel or too sparse; made bigger, denser and closer. `artifacts/living-air-accents.jpg`.

## D196 — Cloud quality level: High (today), Medium, Low (2026-10-25)
From the plan (cheaper clouds only as extra options; Tom: "I just hope I can use at least the quality as we have now").
Setting **Cloud quality level** (`sky.cloud_cost`): High = as before; Medium = the fine
billow detail within 8 km (was 18), steps ×1.3 longer and ×0.77 fewer (same reach); Low = detail within 4 km, steps
×1.6 / ×0.62. Suite **cloudlevels** (A-B-C ×2, Tom's settings): High → Medium → Low, horizon 45 → 49 → 50 FPS, broken
cover 63 → 71 → 76, summit 57 → 59 → 61, Tom's ridge 42 → 50 → 53, valley 59 → 61 → 63. Look
(`artifacts/cloud-quality-levels.jpg`): broken cover and noon nearly identical; on the ridge Medium and Low lose some of
the thinner clouds.

## D197 — Cloud softness (draft): little effect; the "foam" look is not the edges (2026-10-25)
Tom: "about the clouds, they still look like foam. They look like almost a solid object." Draft **Cloud softness**
(`sky.cloud_soft`): density^1.7 in the thin parts (cores unchanged), extinction ×0.7. Paired captures
(`artifacts/cloud-softness-draft.jpg`, suite cloudsoft): edges slightly softer in broken cover, noon cumulus nearly the
same, inside the summit cloud grey instead of deep blue. It does not change what reads as foam. Remaining suspects for
"solid object": flat, even shading of the lit sides (the multiple-scattering and ambient terms flatten the inside), the
reference look's denser, crisper setting (`cloud_look`, sigma ×1.25), dense caps (Tom has *Cloud caps → dense*, ×3.5),
the strong biome mood tinting the clouds. Needs Tom's dump of a foam moment (or a reference photo of what he expects).

## D198 — "The clouds look posterized": flat-lit lobes; smooth shading draft (2026-10-25)
Tom (on the D196/D197 captures): "the foaminess … it looks like the clouds are posterized". Checked at the pixel level:
no colour banding. Each cloud lobe has one nearly flat colour inside, with a soft but sudden edge to the next lobe: the
cloud is opaque within tens of metres, so only its skin shows, and that skin is lit by (a) a self-shadow from six light
steps starting at 60 m (near binary: fully lit or shaded) and (b) flat sky light. Overlapping lobes read as flat cut-outs.
Exposure, cloud look, cloud shape and glow do not change it (suite posterize). Draft **Cloud shading → smooth**
(`sky.cloud_shading`): nine light steps from 20 m with a per-pixel offset, higher scattering orders carrying more, and
sky-light occlusion from three density samples (above at 90 / 300 m, toward the camera at 120 m). Result
(`artifacts/cloud-shading-draft.jpg`): darker folds and more contrast in the noon cumulus, but the lobes still read as
flat shapes; cost up to ~30 % near and inside clouds (Tom's ridge 58 → 40 FPS). The real cause is likely the detail:
billows are carved by a 64³ noise, too coarse to shade within a lobe — a finer or procedural detail noise is the bigger
fix (with Tom's say on the look).

## D199 — Finer cloud detail noise: no visible change; the flat look is the lighting (2026-10-25)
Tom: "try the finer cloud detail noise as a switchable draft". Draft **Cloud detail → fine** (`sky.cloud_fine`): a 128³
detail noise (Worley fbm at 8 / 16 / 32 cells and a value fbm, built on start-up only when on) carving the billows, its
finest layer within ~3–9 km. Suite **cloudfine** (A-B-A-B): no measurable cost, and no visible change
(`artifacts/cloud-fine-detail.jpg`): the cumulus Tom sees are 5–15 km away, where detail that fine is below a pixel.
**So the flat, "posterized" look is the lighting**: the shaded parts are too bright and even (strong sky light, short
self-shadow), lit and shaded areas meeting in a sharp line. Test with the existing dev switch `--cloud-dev=1,y`
(deeper self-shadow, darker bases; `artifacts/cloud-self-shadow-test.jpg`, noon cumulus: y = 0 / 1 / 2): y = 1 gives lit
sides against darker shaded masses — the lobes read as volumes; y = 2 too dark. A look choice: asked Tom. Tom: "keep today's
shading for now" — nothing changed; the self-shadow test stays a dev switch, Cloud shading / detail drafts off.

## D200 — "Everything so hazy, bland, I feel like starting over": two settings, not the system (2026-10-25)
Tom (build 101, dumps 171147–171411): "in the mountains the whole area is filled with clouds even though the coverage is
small … constantly in the fog … sun glare fills the screen … so bland". In his settings at that moment:
* **Wind strength 3.9** (`sky.cloud_speed`, normal 1; with simulated weather off the classic wind takes it): a 19–20 m/s
  gale in every dump → dust in dry country (air load 0.8 in the badlands, dust 0.99), haze, air rays and glare lit by it.
* **Cloud base → above the sea** (build 84's 1,500 m): his mountain dumps stand at 1,746 and 1,910 m — inside the cloud
  layer, so even 40–45 % cover is grey fog all round.
Rebuilt from his dumps (`artifacts/hazy-mountains-fix.jpg`): with normal wind the badlands view is clear and colourful
(air load 0.8 → 0.07); the alpine view stays fog until the cloud base is above the land, then clear with clouds overhead.
Also stacked: many drafts at once (cloud sea, caps dense, body, one pass, layers, air rays high with Rays strength 2.45,
light beams 2.65, saturation 1.5, strong biome moods) — hard to judge any one of them. Proposed to Tom: a clean,
recommended baseline instead of starting over.

## D201 — A clean settings baseline for Tom; the sun dims behind clouds (2026-10-25)
**Baseline** (Tom: "back up my settings and set a clean recommended baseline: Wind strength 1, cloud base above the land,
drafts off except the ones you recommend, normal look values"). Game closed; backup
`%APPDATA%/Thornwake/rewrite_settings.before-baseline-20261025.cfg`; script `tools/settings_baseline.py`. Look: the
Natural look preset (haze 1, glow 0.6, sun shafts 0.6, god ray contrast 0, light beams 1, ray scatter 0.5, air rays
medium, rays by the weather, rays strength 1, wind waves 1, saturation 1); the rest of the look at defaults (exposure 1,
sun glare 1, storm and forest darkness 0.5, leaf translucency 0.8, biome moods off, lens build 54, cloud shadows 0.55;
natural sun style kept). Drafts on: cloud base above the land, rounded clouds, one pass in the layer, cloud layers,
moonlight, Living air subtle. Off: cloud sea, dense caps, cloud body, mountains shade clouds, turbulence, height haze,
softness / shading / fine detail. Wind strength 1. His three dump spots afterwards (`artifacts/clean-baseline.jpg`): clear,
coloured, clouds overhead instead of fog.
**Sun behind clouds** (Tom: "the sun is always so bright, blowing the whole screen … no shadows from the clouds, like the
sun just doesn't care about the clouds"). The cloud shadows were only a decal darkening the ground's colour; the sunlight
on the player, plants and the haze, and the glare, stayed full. New setting **Sun behind clouds** (`sky.sun_clouds`,
default *dims*; *build 101* the old way): the cloud map (same curve as the shadow decal) is sampled where the camera's ray
toward the sun crosses the mid deck; covered, the sun's direct light ×0.22 (shadows fade) and the haze's sunlight ×0.15
(no glare), eased over ~1.5 s. Captured at his grassland dump (`artifacts/sun-behind-clouds.jpg`): glare gone, soft
light. Note: a capture with `--dump` saves the settings file (it only added the new setting's default here).

## D202 — The cream-white sky near the sun: the air pass's glow, now by the haze (2026-10-25)
Tom (build 102, dump 173946, badlands 10:43, looking up toward the sun): "am I looking at the sun through the cloud?"
No: sun behind clouds 0, and with the clouds off the sky was the same cream-white. Switching effects off one at a time:
only *Rays in open air* removes it — its sky term adds a broad glow toward the sun (pow 3, ~45° wide) at full gain
(× Rays strength, Tom 2.5), whatever the haze: in clear, dry air (air load 0.07) half the sky glared. New setting **Glow
round the sun** (`sky.sky_glow`, default *by the haze*; *build 102* the old glow): the sky term × 0.12–1 by the air load
(0.08–0.6) and falls off as pow 10. His dump: blue sky and sunlit clouds; a damp sunrise (air load 0.35) keeps its glow
(`artifacts/sun-glow-fix.jpg`). Note: captures add new settings' default lines to the player's settings file (nothing else).

## D203 — Flat cloud bottoms: draft *Cloud bases → shaped* (2026-10-25)
Tom (after build 103): "the bottoms of the clouds look flat, without details". Three causes in `SkyCommon.gdshaderinc`:
each cloud's base is one near-level plane (the rounded shape only shifts it per cloud), the reference look keeps the
base flat on purpose, and its light pulls every underside to one flat blue-grey. New setting **Cloud bases**
(`sky.cloud_bases`, default *build 103*; *shaped (draft)*):
* the base in lumps (~0.5–1.5 km, stretched into rolls along the wind in a breeze) and rising toward each cloud's thin
  edges, lowest under the core — a rounded underside; only the base moves, the top stays;
* over its lowest ~150 m a coarse 3D noise decides how far down the cloud reaches: lobes with relief to shade; a quicker
  density onset at the base;
* on the underside only (no cloud 70 m below the sample) the sky light from above is taken by the cloud overhead (two
  cheap density samples 130 / 400 m up): darker under thick cores, a little lighter under thin edges; applied after the
  reference blue-grey, so the colour stays and the base is shaded.
Tried and changed on the way (suite **cloudbases**: under the bases from 400 m, close cumulus, broken cover looking up,
late afternoon, horizon noon; A-B each): (1) the occlusion on every low sample greyed the sunlit sides of far cumulus,
and weakening the blue-grey made the bases dull — now underside-only, after the colour; (2) cores hanging 250 m lower
reached the gap between the two cloud passes at the horizon (a hard line flying under the layer), and widening the
one-pass margin for it doubled the cost there (14 → 27 ms) — now the edges rise instead; (3) lobes from the billow noise
alone crinkled the base like foil at sunset — now a coarser noise, gentler. Result (`artifacts/cloud-bases-draft.jpg`):
relief, darker cores and lighter edges under overhead cloud, the white sunlit cumulus unchanged; cost +0.1–0.8 ms GPU.
Off by default: a look decision for Tom.

## D204 — Wind wisps as swooshes (2026-10-25)
Tom (after build 104): "maybe we should fix the wind wisps". Captured at the windy badlands and forest launchers
(`artifacts/wisps/`): build 99's wisps (D190) are 6 cm cross-shaped ribbon trails ~10 m long — hard, straight, thin
lines; near the camera a scratch across the screen, edge-on a wire, nothing like moving air. New setting **Wind wisps**
(`fx.wind_wisps`, Lighting and effects; default *swooshes*, *build 104* the old trails), with Living air:
* each particle is a short stroke (`WindWisp.gdshader` on a 48-segment strip, `AmbientLife.SwooshMesh`): 5–13 m by the
  wind, a camera-facing ribbon up to 0.3 m wide, bent into a gentle S, about half ending in an open curl rolling over;
  drawn on along the wind over the first 60 % of its 2.6 s life and wiped from the tail, tapered at both ends;
* none within ~4–9 m of the camera (no strokes across the screen), faded out beyond ~40 m; still from ~4 m/s, more in
  gusts, almost none in rain or under a canopy; up to 10 at a time;
* unshaded, tinted by the light (the sun's colour toward the fog's, Atmosphere → `AmbientLife.Tint`). Tried: plain white
  read as cool grey in an orange evening; lit by the scene (camera-facing normal) they did not draw at all.
Close-ups old vs new: `artifacts/wind-wisps-swooshes.jpg`. Motion is the point: Tom to judge in play.

## D205 — Wind wisps with strands (2026-10-25)
Tom, with a reference (a soft blue-white haze band with fine bright threads braided through it): "can we make the wisp wind
trails a little bit more detailed … very subtle, but still. I like how they behave." *Wind wisps* gains a third option,
**swooshes with strands** (the new default; *swooshes* = D204, *build 104* = the old trails): the stroke is 0.65 m wide, a
faint haze mottled along it, and three or four fine strands, each on its own wave across the stroke so they cross and
part, brighter and dimmer along their length, gathered where the stroke tapers. First try: strands under a pixel wide
sparkled into grain (with TAA) — now never thinner than ~1.3 pixels, fainter instead when far. Test flag
`--wisp-test` (every swoosh slot busy, 10–25 m in front of the camera). Close-up: `artifacts/wisps/strand-2b/z.jpg`.

## D206 — Esc → Weather test: rain strength, wind and lightning by hand (2026-10-25)
Tom: "for the rain effect and storm effect, I need proper tools to test lightnings and rain intensity". Before: H (rain on
at one strength), L (one strike ahead, simulated weather only), `--rain-here` (ignored with the weather off — Tom plays
with it off). New tab **Weather test** in the Esc menu (`WorldLab.WeatherTest.cs`), test overrides only, nothing saved:
* **Rain here**: on/off, strength 0–1 with a readout (drizzle … downpour) and buttons Drizzle / Light / Moderate / Heavy /
  Downpour; works with the weather off too (and so does `--rain-here`);
* **Wind**: on/off, speed 0–30 m/s, the direction it blows from (compass); `Wind.ForceDirection` beside `ForceSpeed`;
* **Lightning**: strike ahead at 150 m, 400 m, 1, 3, 8 or 20 km; a **test storm** striking all around every ~1–30 s
  (mostly 1–8 km, now and then within 1 km); thunder at the speed of sound as before. With the classic weather model the
  test makes its own Lightning node and steps it;
* a live line: rain, wind and the weather model in use.

## D207 — Rain by strength: slanted by the wind, drizzle to downpour, splashes on the ground (2026-10-25)
Tom: "the direction of raindrops should be determined by the wind direction. Maybe the raindrops splashing on surfaces
during the heavy storm … Also, small rain should look different." Build 104's rain: upright billboards (the drops moved
slanted but stood vertical, slant 0.04 per m/s), the same 0.55 m streak in any rain, splashes only on water. And with TAA
(Tom's AA) the 1 cm, 20 % streaks were blended away to ~10 %: rain hardly showed at all. New setting **Rain look**
(`sim.rain_look`, default *by strength*; *build 104* the old):
* each drop a streak along its own velocity (`RainStreak.gdshaderinc`): fall 3.2 m/s (drizzle) … 9.5 m/s (downpour) plus
  the wind's drift (0.85 … 0.65 of the wind speed: small drops follow it more), so in 10 m/s of wind a downpour leans
  ~35°; length = its movement in ~1/18 s; width 0.8 … 2.2 cm and opacity 0.28 … 0.55 by strength; never under ~1.2 px;
  fading in and out over its life, near the camera and beyond ~20 m;
* drops born through a 32 × 14 × 32 m volume around and upwind of the camera (was 56 m wide, 6 m deep, from 14 m up:
  spread over 52 m the near rain was too sparse to read); up to 24 000 (also with the classic model);
* with TAA or FSR 2 the streak is drawn in the opaque pass with hashed transparency (`RainStreakTaa.gdshader`), so it
  writes motion vectors and survives the temporal filter; its core near solid (a low hashed alpha left dotted lines);
  other AA modes keep the transparent streak;
* splashes from moderate rain on (> 0.3): crowns (`RainSplash`, ring weakened) on the first surface straight down —
  terrain, rocks, logs, objects, roofs — 2–16 m around the camera, from a pool of 1,024 points (96 moved a frame,
  `Atmosphere.SurfaceY` from WorldLab, a physics ray). Tried first: the drops colliding with a height field and splashing
  through a sub-emitter — nothing appeared.
Captures (`artifacts/rain-by-strength.jpg`: drizzle, moderate, downpour vs build 104; `artifacts/rain-splashes.jpg`).
Not yet (Tom and Noor's Weather 2.0 notes, `docs/Thornwake_Weather_2_0_Suggestions.md`): rain stopping under shelter,
wetness by material and over time, dripping trees, splash kinds by surface.

## D208 — Each rain streak along its own drop's motion (2026-10-25)
Tom on build 105: "how the rain is being drawn, these lines, is changing direction. That's good, but the lines are always
oriented the same way." The streaks took their angle from one uniform, the wind of the current frame, while each drop
keeps the velocity it was born with for its 1.4 s: every line was parallel and all of them turned together with each
gust or wind change, not with their own drop. Now the particle's Y axis follows its velocity (`ParticleFlagAlignY`) and
the streak lies along it (`RainStreak.gdshaderinc`; the uniform only a fallback); the drops' direction spread 2° → 5°
and speed ±8 % → ±15 %, so lines differ a little. When the wind turns, new drops lean the new way and the rain swings
over within ~1.5 s. Same overall slant (`artifacts/rain-per-drop.jpg`). Part of the draft *Rain look → by strength*;
build 105 (`5008995`) is the return point.

## D209 — The rain no longer turns with the camera (2026-10-25)
Tom on build 106: "the rain's direction shouldn't matter to where the camera is looking." The rain emitter hangs on the
camera, and a particle's direction is taken in its emitter's frame: the drops' fall (and since D208 the streaks along
it) turned with the view — at 45°, 135°, 225° and 315° of camera yaw every streak leaned the same way on screen
(`artifacts/rain/turn-before`). Also behind Tom's first note on 105 (the lines kept one angle while the drops moved
otherwise: then the streak took the world wind, the motion the camera's frame). Now, with *Rain look → by strength*, the
emitter is top level and placed each frame at the camera's position with no rotation; facing opposite ways the streaks
lean opposite ways on screen (`artifacts/rain-world-fixed.jpg`). Build 104's rain keeps its old emitter (the return
option). The wind swooshes had the same fault (drift and their upwind area turned with the view): their emitter is top
level too. Not changed: the biome motes (meant to sit in front of the camera; their wind comes through gravity, which is
in world space) and build 104's wind trails (the return option).

## D210 — Rain light: the light and a grey veil by the rain's strength (draft) (2026-10-25)
Tom: "when it's raining, especially during the downpour, the lighting conditions should change" (and Noor's Weather 2.0
notes §6: drizzle a soft veil with visibility kept, heavy rain a strong loss of contrast at middle and long range, a
downpour a substantial veil with readable silhouettes). Before (`artifacts/rainlight/a*`): the storm's darkening starts
only from moderate rain — drizzle was a sunny day with streaks; moderate rain and a downpour looked alike, saturated and
contrasty, the hills 1–2 km away crisp (fog at most ×4: ~8 km of visibility). New setting **Rain light**
(`sim.rain_light`, Simulation; default *by strength (draft)*; *build 107* = as before). From the rain here, eased over
~8 s like the storm:
* drizzle already closes the sky (cover toward overcast by ~0.15 of rain) and softens the sun (gloom up to 0.9, the
  sun's storm share 0.6) — a first try closing toward 0.3 left drizzle under a broken sunny sky, and with the sky closed
  but the sun untouched the land stayed sunlit;
* a grey veil of depth fog: + 0.0023 × rain^1.5 (visibility roughly 15 km in drizzle, ~3 km moderate, ~1 km downpour);
  the fog's sun glow and blue aerial tint fade with it;
* saturation × (1 − 0.35 × rain), contrast × (1 − 0.1 × rain).
Captures (`artifacts/rain-light.jpg`): clear, drizzle, moderate, downpour. Lens drops (Tom's optional idea) are in the
ideas backlog.

## D211 — Shelter: no rain under roofs and overhangs (2026-10-25)
Tom: "go on with shelter: no rain under roofs and overhangs" (Noor's Weather 2.0 notes §5). New setting **Rain under
cover** (`sim.rain_shelter`, Simulation; default *stops under cover*; *build 107* = falls through), with Rain look by
strength:
* a **cover map** (`Atmosphere.UpdateCover`): the first surface rain lands on, 1 m cells over 40 m around the camera
  (a little upwind), held toroidally with the cell each texel holds; each cell cast once when it comes into range
  (nearest first, ≤ 40 a frame while moving), refreshed in the background 8 a frame within ~8 m (a roof just built
  shelters within ~0.4 s at 60 FPS) and 2 a frame beyond;
* `SurfaceY` (WorldLab) passes through trunks, logs and bushes (cylinders, capsules): roofs, floors, rocks and terrain
  count; on a trunk's collider a splash had stood in the air, and each trunk would have left a dry column;
* each **streak** checks its own path back up (rises 0, 1, 2.5, 5 m against its velocity): a surface above where it was
  hides it — under a roof yes, blown in under the windward eave no, in the lee just outside a wall yes (rain shadow);
* the **splashes** take their height from the cover map (smoothed between cells, a roof's edge kept sharp): no rays of
  their own; they land on roofs, not under them;
* the **rain sound** muffles under cover at the camera (hiss and single drops down, the deeper roar kept;
  `Lightning.Shelter`), and forced rain (Weather test, `--rain-here`) now brings the rain sound with the weather off.
Cost: the first version cast 100 cover rays and 96 splash rays a frame — ~3 ms of CPU in a downpour (the splash rays were
already in builds 105–107); now ~0.2 ms standing, more for a moment while new cells fill as you move. Tested with the
build test's hut in a downpour with wind (`artifacts/rain-shelter.jpg`): rain inside the closed hut before, none now.
Not yet: canopies (trees let the rain through), the lean-to and campfire (their collision is an aiming box on the
blueprint layer), rock overhangs seen only in principle (no test spot), sheltered ground staying dry.

## D212 — Wet look by material, soaking and drying over time (2026-10-25)
Tom: "go on with wetness over time by material" (Noor's Weather 2.0 notes §2 and §10). Before: one wetness value, soaked in
~30 s of rain (only from 0.1 of rain: drizzle never wetted), dried in a fixed ~6 min, and the terrain alone reacted —
evenly ×0.7 darker and equally glossy; boulders, bark, grass blades and built pieces stayed dry-looking. New setting
**Wet look** (`sim.wet_look`, Simulation; default *by material*; *build 107 (even)*; the shaders read it as `rain_now.y`):
* **over time**: drizzle wets too (full in ~4 min of drizzle, ~30 s of a downpour); drying by the sun on the ground, the
  wind and the hour — ~3 min in a sunny breeze, ~6 under cloud, ~15 at night (puddles the same factor);
* **terrain by material** (TerrainBody): as the wetness falls each ground dries in turn, in patches — rock first (×0.6
  darker, glossy, roughness 0.28), grass (a richer green ×0.8, roughness 0.8: no plastic shine), sand (×0.66, richer),
  earth and paths last (×0.56, roughness 0.48); the canopy keeps ~30 % of the rain off the forest floor;
* **boulders** (Rock): dark and glossy, the tops most, drying first; **bark** darker (its shader has no specular);
  **grass blades** a richer, darker green; **built pieces** (GameplayModels): wood and stone ×0.65 and a little glossy,
  thatch ×0.7.
Captures with `--wet` (`artifacts/wet-by-material.jpg`, `artifacts/wet-ground-zoom.jpg`, `artifacts/wet-hut.jpg`): soaked,
the path dark with a sheen and the grass richer; half dried, the grass back and the path still wet; a boulder catches the
sun when wet. Not yet: sheltered ground staying dry (the cover map is not in the terrain shader), wet characters, drips.

## D213 — Trees in the rain, splash kinds, rain sound under leaves (2026-10-25)
Tom: "go for it" (the next items of Noor's Weather 2.0 notes: §4 vegetation, §3 impacts by material, §8 sound). New
setting **Trees in the rain** (`sim.rain_trees`, Simulation; default *catch and drip*; *build 108* = falls through):
* **crown map**: the trees within ~26 m (WorldLab, twice a second, from `Vegetation.TreesNear` and each species' crown
  from its model, `TreeCatalog.CrownOf`: radius ~0.85 × half width, underside ~30 % of the height) drawn into a 48 × 48 m
  map of crown undersides; a rain streak below a crown is caught by the leaves 75 % of the time;
* **drips**: the leaves' own wetness soaks up in ~1 min of rain and dries over ~2–6 min after it (sun and wind faster);
  while wet, up to 700 larger, slower drops (34 cm streaks) fall from random points under the crowns — more in gusts,
  and on after the rain stops until the leaves dry; they land like the rain (the cover map). First try at 22 × 1.6 cm read
  as specks;
* **splash kinds**: the cover map remembers whether a cell is the ground or a hard surface above it (a roof, a rock, a
  log: > 15 cm over the terrain); splashes there are bright crowns with many droplets, on the ground smaller and dull,
  in the woods (leaf litter) fainter still (`RainSplash` reads the point's colour);
* **sound**: under wet leaves the rain's hiss softens and the patter gets busier; after the rain, single drips keep
  ticking a few a second while the leaves drip (`Lightning.LeafDrip`).
Also: the cover map updated every frame in dry weather (~0.2 ms, since D211); now only while it rains or the leaves drip.
Captures (`artifacts/rain-trees.jpg`: moderate rain under trees, build 108 vs catch and drip, after the rain;
`artifacts/rain-drips.jpg`). Not seen: the hard-surface crowns on a roof (no capture framed one) and the sound (not
audible in captures).

## D214 — Dry ground under cover; mist after rain by conditions (draft) (2026-10-25)
Tom: "keep going with Noor's list: dry ground under shelter and after-rain mist" (notes §5, §10).
* **Dry under cover** (with *Rain under cover* and *Wet look by material*): the rain's cover map is now a global
  (`rain_cover`, project.godot) and `rain_now.z` says it is valid; the terrain (within 30 m) stays dry and without puddles
  where a surface stands > 0.3 m above it, with a soft, ragged ~0.5 m edge (four taps, jittered); grass tufts under
  cover keep their dry colour. Beyond the 40 m map or before it fills, the ground is as before. Test tool: Esc →
  Weather test → *Put a test roof ahead* (a 4 × 4 m board on posts, 2.4 m up; not saved) and `--test-roof`. Capture
  (`artifacts/dry-under-roof.jpg`): soaked ground with puddles under the roof before, dry now. Known: right after the
  world origin shifts, the map's old cells may mark the wrong spots for a few seconds until re-cast.
* **Mist after rain** (setting `sim.after_rain_mist`, default *by conditions (draft)*; *build 108* = as before: the same
  mist after any rain at any hour, ×0.35 of the wetness): wet ground breathes mist into calm, cool air — up to ~1.45 ×
  the old amount (and from wetness 0.1, full by 0.6); wind carries it off (gone by ~12 m/s), the midday sun under a
  clear sky cuts it by ~70 %, the woods hold ~40 % more; as the sun dries the ground (the last third of the wetness) the
  mist lifts off it, up to ~25 m, and thins with the wetness. Captures (`artifacts/mist-after-rain.jpg`): a calm evening
  after rain 0.29 → 0.42 mist, a windy noon 0.24 → 0.07; a calm dawn unchanged (the dawn mist is already at its cap).
  Subtle on open plains, where the mist lies in the valleys below; the lift not yet seen in motion.

## D215 — Wet characters and footstep splashes (2026-10-25)
Tom: "keep going with Noor's list" (notes §9: players look progressively wet, clothing darkens, fading after shelter;
small splashes when moving through wet or shallow-water surfaces). Part of *Wet look → by material* (build 107 = off):
* **wet figures** (`Character.Wet`, `WetOverlay.gdshader`): an overlay multiplying each part — cloth, trousers, boots and
  hair up to ×0.62, skin ×0.92 (a per-figure instance uniform). Alden's own: out in the rain soaks in ~40 s of a downpour
  (minutes of drizzle), much slower under cover or a thick canopy; swimming soaks at once; dries over ~4 min. Other
  players (`Character.AmbientWet`) take the leaves' wetness (soak with the rain, dry after it) — there is no shelter
  information for them. Capture (`artifacts/wet-character.jpg`): the same downpour, the tunic's pixels 54,69,65 → 33,44,42,
  skin unchanged;
* **footstep splashes**: the walk animation raises a footfall each time the legs pass (~3.5 a second walking); on wet
  ground a crown of droplets at the foot (stronger with more wetness), in puddles and shallow water a full one; two
  one-shot emitters, one per foot (a manual emit from an idle emitter drew nothing; at 0.42 m they did not read, now
  0.75 m). Test flag `--walk-test` (walks forward). Capture (`artifacts/foot-splash.jpg`): a splash behind the foot.
Rain on water (§7) not changed: the water already rings with the rain (`rain_now`).

## D216 — Sun showers, drips from roof edges, lightning lights the rain (2026-10-25)
Tom: "keep going with the rest of Noor's list".
* **Sun showers** (§6, "warm sunlit terrain alongside rain", with *Rain light by strength*): rain from a mostly open
  sky — the weather's own cover below ~0.6 in light or moderate rain, or Esc → Weather test → *Sun shower* (and
  `--sun-shower`). The storm's darkening (×0.15), the rain light's grey sheet (none) and most of its veil (×0.35) stay
  away, the fog keeps the sun's glow; the rainbow (Sky) shows, as the storm is low and the ground wet. Capture
  (`artifacts/sun-shower.jpg`): the same moderate rain at 16:30, grey vs blue gaps, a stronger bow, sunlit drops.
* **Drips from roof and ledge edges** (§5, "water drips at the edge of the rock", roof-edge drips): twice a second the
  cover map's hard cells (roofs, rocks, logs) whose neighbour is open or > 0.5 m lower are the edges; while wet (the
  leaves' wetness: in the rain and minutes after) drips fall just past them, from the same drip emitter as the trees —
  half of the drips each when both are near (by count the crowns took nearly all). Capture: the test roof
  (`artifacts/roof-edge-drips.jpg`).
* **Lightning lights the rain** (§6): the streaks turn toward the flash's blue-white with the strike's brightness
  (fading over ~4 km). Multiplying the night tint left them as dark lines in the flash (`artifacts/lightning-rain.jpg`).
Not done from §9: animals seeking cover (the animal AI); §7 rain on water already rings.

## D217 — Animals seek cover in heavy rain; raindrops on the lens (optional) (2026-10-25)
Tom: "please continue" — the last item of Noor's Weather 2.0 notes and Tom's own idea from earlier.
* **Animals seek cover** (§9; with *Trees in the rain*): the host gives the wildlife the rain where they are
  (`Wildlife.Storm`, ×1.2 in thunder). Above ~0.55, a grazer's next calm choice: under a tree (a trunk within ~3 m)
  it stands or grazes 10–25 s; in the open it walks (85 %) to a spot beside the nearest trunk or rock within ~35 m
  (rings of 12 directions, nearest first). Predators lie low (75 % idle 8–20 s). Fright and chases are unchanged.
  Measured (temporary log, six deer spawned at the grassland spot): grazers within 3 m of a trunk 5 of 24 dry,
  25 of 25 in a downpour. Synced as before (the host simulates).
* **Lens drops** (Tom: "a spray, maybe optional … raindrops on the camera lens, not too big"): setting *Lens drops*
  (`fx.lens_drops`, Lighting and effects, **off** by default). A full-screen pass (`LensDrops.gdshader`, drawn only while
  drops are on): two layers of cells, each drop appearing at its own moment, beading 3–7 s, a third sliding down with a
  faint trail, then drying; a drop is a small lens (the picture from across its centre, blurred, a darker rim). How
  many: the rain's strength × how much you look into it (upwind and up) × not under cover × fewer under trees; none
  under water or in snow; they build over ~3 s and dry over ~8 s. Test flag `--lens-test`. Capture:
  `artifacts/lens-drops.jpg`. Drops 1–2 % of the screen height.

## D218 — Lens drops run down with lingering trails, refraction and dispersion; mist band fixed (2026-10-25)
Tom on D217's lens drops: "more realistic and dropping down the camera lens in a natural way", "refraction and the light
dispersion, so I can see the basic colours — maybe not green and red", "leaving trails that disappear slowly".
`LensDrops.gdshader` rewritten:
* **beads** land, sit and evaporate (shrinking over 6–14 s);
* **runners**: in lanes, now and then a bigger drop runs down from above the top to below the bottom in stick-slip jerks,
  wandering sideways along a fixed path, wiping the beads off it; behind it a wet smear and a row of tiny beads that
  **linger and dry over ~7 s** (the age since the drop passed each height; the previous run's trail is kept too, so it
  stays after the drop has left the screen);
* **refraction**: each drop a spherical cap — the picture from across its centre, pulled harder toward the rim, lit on
  its upper edge, darker at the lower rim; **dispersion**: red, green and blue sampled at 0.88–1.34 × the offset
  (the split grows toward the rim) and a faint spectral fringe round the rim.
Capture (`artifacts/lens-drops-trails.jpg`): two runners' wavy trails with bead rows; a bead with a cool/warm fringe.
Also: a horizontal grey band across the treetops in the rain captures was the after-rain mist (D214) lifting while it
still rained (the ground barely wet at a rain's start); the lift now waits until the rain has stopped.

## D219 — Lens drops: a teardrop flowing into a thin, refracting trail (2026-10-25)
Tom on D218: "when the drop drips down … the trail should be thinner and not cut off like that … smoother, the
transition between the trail and the drop", then "the trail sometimes is barely visible; it should also be refracting
and dispersing the light a little". `LensDrops.gdshader`:
* a running drop is a **teardrop** (`tear`): round below, drawn out ~2.6 radii above into a neck narrowing to ~0.2 of
  its width, so it flows into the trail without a step;
* the **trail** is a gaussian across (soft edges, no hard band), 0.14 of the drop's radius wide (0.32 in the neck),
  narrowing as it dries; it fades in from inside the drop's tail rather than starting at a line; its tiny beads are
  smaller, fewer and none in the neck;
* the trail is a **thin cylindrical lens** itself: the picture from across it, flipped sideways, with the drops'
  dispersion and rim fringe — a visible glassy line with darker edges, colour where it crosses detail.
Capture (`artifacts/lens-trail-smooth.jpg`): wavy trails as soft glassy lines over the sky.

## D220 — Lens drops tuned: readable beads, drops that gather then run (2026-10-25)
Tom: "tune the lens drops more first". Over a busy forest (burst captures at the forest and grassland spots, downpour)
the drops melted into the picture and the runners crawled evenly from above the top for 4–12 s. `LensDrops.gdshader`:
* **readable**: beads 0.16–0.38 of their cell (were 0.12–0.32), the picture through them sharper (mip 0.5) and from a
  wider angle; a thin dark outline at the rim and a small highlight up-left; edge light only toward the rim (at the
  centre the direction is undefined and drew a pinched cross); fewer beads (rates ×0.6 — they read as soap bubbles);
* **dispersion softer**: the split 0.05–0.15 (was 0.12–0.34; runners showed harsh red/green bands), the rim fringe
  halved;
* **runners gather, then run**: each first sits as a bead somewhere in the upper half of the lens, growing as it gathers
  water (30–55 % of its cycle), then breaks loose and runs down, speeding up (travel ∝ t^1.3), cycles of 3.5–7 s:
  a drop crosses the screen in ~2–5 s; the trail starts where it gathered, a little wider (0.2 of the drop) and a
  stronger sideways lens (×3.2).
Captures: `artifacts/lens-drops-bead.jpg`, `artifacts/lens-drops-runner.jpg`. Still off by default (Lens drops).

## D221 — Rain 2.1: smooth streaks, rain in depth, rain-mist gusts (2026-10-27)
Tom on build 110: nights stay as they are ("pitch black should be pitch black … I kind of like how it is"; the darkness
captures: day rain and forest readable, very dark nights near black, as chosen); "the raindrops … are a little bit
grainy"; and his and Noor's "Rain 2.1" suggestions (depth and density, visibility by rain, local rain-mist gusts,
TAA-stable, settings for testing).
* **Smooth streaks**: *Rain look* gains *by strength, smooth* (the new default; *by strength (build 110, dithered)* and
  *build 104* stay). With TAA or FSR 2 the streak is drawn in the opaque pass cut by a scissor (`RainStreakSolid`), no
  dither: thin solid lines (≥ ~2 px) whose edges the temporal filter softens; a fainter drop is thinner and shorter.
  The hashed ones sparkled into broken dotted lines (`artifacts/rain-smooth-streaks.jpg`).
* **Rain in depth** (`sim.rain_depth`, default *layers*): two cylinders of procedural rain around the camera at ~22 m
  and ~45 m (`RainLayers.gdshader`), beyond the particle rain; a streak's place is its world angle and height, so turning
  the view never moves it; it leans by the wind's drift along the cylinder on each side (consistent with the near drops
  when facing across the wind both ways, `artifacts/rain-in-depth.jpg`), falls at the rain's speed, hidden by the scene,
  fogged like it. First version too sparse to see; columns 10 / 8.5 cm, 70 / 90 % of them in a downpour, alpha up to
  0.34, lines ≥ ~1 px (thinner, TAA blended them away).
* **Visibility**: D210's rain veil already matches Noor's table (drizzle almost none … downpour: hills to silhouettes,
  near things readable); unchanged.
* **Rain-mist gusts** (`sim.rain_mist`, draft, default on; needs volumetric fog): a fog volume around the player
  (80 × 24 × 80 m, `RainMist.gdshader`) of sheets stretched ×3.2 along the wind, carried at its speed, shredded by finer
  noise, low (first ~14 m), in ~40 m patches; from rain ~0.4, full in a downpour, stronger in gusts, halved under cover.
  First lit only by the (rain-dimmed) sun it read as a darkening veil — now it glows with the haze's own light.
  (`fog()` takes no `return` either: the first version failed to compile and greyed the whole view.) Subtle in stills
  (`artifacts/rain-mist-gusts.jpg`); to judge in motion. Cost not measured.

## D222 — Rain in depth without arcs or a circle; mist gusts in grey rain (2026-10-27)
Tom on build 111 (dumps 184925, 185035, 185055, badlands, downpour, wind 10): "this weird curvy pattern in the rain",
"the border of the background rain is kind of abrupt … the circle is visible", and the mist gusts only showed with the
sun shower on. Note: his *Rain look* was still *by strength (build 110, dithered)* — the saved value stayed when D221
changed the default — and Rain strength 3.6.
* **Arcs**: the layers' columns, packed closer than a pixel, beat against the pixel grid in curved moiré bands, and the
  wind shear counted from the world's zero height sheared columns tens of metres high up into long arcs. Now columns
  under ~5 px apart fade out (`streaks`, by fwidth), a coarser soft octave (6 × the spacing, short) stands in for the
  unresolved rain, the shear counts from the camera's height, and the layers fade out 10–25 m above the eye.
* **Circle**: each layer now stands for the rain between it and what is behind (depth buffer): its coverage
  1 − exp(−(scene − layer) / 20 m, 60 m) — nothing on the ground just past it, more on far land, full against the sky.
  Layers at 16 m (just past the drops' fade) and 40 m; 160 m tall (the 50 m one's bottom showed looking down a slope).
* **Mist gusts in grey rain**: their glow is the haze light × (1 + 3.5 × gloom) outside sun showers (the dim rain light
  made them vanish).
Rebuilt from his dumps (`artifacts/rain-depth-fixed.jpg`: his 185035 vs now; `artifacts/rain-mist-grey.jpg`: mist sheets
in ordinary rain and in sun showers).

## D223 — Refractive rain streaks: soft water lenses with fading tails (2026-10-27)
Tom: "these rain streaks are too sharp. The edges cannot stand out too much; maybe adding refraction … and smoothing
the trail a little". *Rain look* gains **by strength, refractive** (the new default; *smooth* D221, *dithered* build 110
and *build 104* stay): each streak a thin falling water lens (`RainStreakRefract.gdshader`, transparent, any AA) — the
picture behind it flipped across its width and a little magnified, a soft highlight down its middle, a gaussian profile
across (no edge), a bright head and a tail fading out (∝ (1 − t)^1.6). Width ≥ ~3–4 px (a lens needs room to show what it
bends). First try at ~0.3 coverage all but vanished under TAA (transparent, no motion vectors, as build 104's rain);
now coverage up to ~2× and a brighter highlight. At Tom's dump 185055 (`artifacts/rain-refractive.jpg`): soft glassy
streaks vs the smooth version's hard, slightly stepped lines.

## D224 — Rain tuning: denser drops, veil over the sky, bigger splashes in harder rain, refraction, lower mist (2026-10-27)
Tom on build 112 (dump 192318, badlands, a sun shower in a downpour, Rain strength 4): the near rain not dense enough;
mist gusts lower and with slight colour variation; splashes sized by the rain, more varied; "I don't see that much of a
refraction … still pretty much white"; "I still can see the mountain … more fog if it's heavy rain"; the lens-drop trails
"start sharp … should be more irregular and disappear irregularly".
* **Denser near rain**: up to 40 000 drops with *Rain look by strength* (was 24 000).
* **Refraction**: the refractive streak shows the picture from ~5 widths around (was 1.6), with the colours split a
  little, and the highlight a thin glint (no white fill: lift 0.04, was 0.18).
* **Splashes**: their size scales with the rain (×0.55 in drizzle … ×1.35 in a downpour), spread 0.3–1.9 with a
  curve (mostly small, now and then a big one).
* **Mist gusts**: mostly within ~3 m of the ground (gone by ~7 m; the volume 16 m tall, 6 m up); sheet to sheet a
  little warmer or cooler, brighter or duller; their glow toward grey and ×(1 + 1.6 gloom) (×4.5 with the badlands' warm
  haze lit a bright orange band at ground level).
* **Veil**: a downpour's added density 0.0026 r^1.5 + 0.0042 (smooth r)² (was 0.0023 + 0.0016); a sun shower keeps
  55 % (was 35 %); and the fog's *sky affect* rises to 0.9 in heavy rain (0.25 otherwise). Measured at his dump the
  mountain was already fully fogged — a flat grey shape — but the sky behind took a quarter of the fog, so it stood out;
  now land and sky merge into the rain (`artifacts/rain-heavy-veil.jpg`).
* **Lens-drop trails**: start softly below the gathering point, uneven in width along their length, broken in places,
  each stretch drying at its own time (0.35–1.25 × the fade); thinner and partly clear with a gentler bend (they read as
  dark ropes) (`artifacts/lens-trails-irregular.jpg`).

## D225 — Strong rain: no arcs in gales, no rainless patch, near rain visible under TAA (2026-10-27)
Tom on build 113 (dumps 195652, 195841/195847, 200238: badlands, a downpour in 25–32 m/s of wind; the last with Rain
strength 0.1): "still this visible weird pattern", "this weird cutoff of the rain … not rendered on the part of the
screen on the mountain", "the main rain is not that visible, and those wider streaks … in the further background … take
over everything".
* **Arcs**: in a gale the rain is near horizontal; the depth layers lean their streaks along the cylinder and wrapped
  them into arcs over the sky. The layers now fade out where |lean| > ~0.7–1.4 (the veil and the near drops carry it);
  their coarse soft octave is fainter (×0.16, was 0.35).
* **Rainless patch**: each drop's shelter test followed its path back up — and the terrain counted as cover: with
  near-horizontal rain the path ran into the slope rising upwind and every drop at its foot was hidden. Only roofs,
  rocks and logs (hard cells) shelter now. Also the drops are born upwind by 0.7 × the wind's drift (a gale carried
  them out of the box in a fraction of a second).
* **Layers vs Rain strength**: the depth layers now scale with Rain strength like the drops (at 0.1 the drops were at
  12 % and the layers at full).
* **Near rain under TAA**: transparent streaks write no motion vectors, so TAA averaged fast drops away — almost nothing
  in a gale (compared with AA off). With TAA / FSR 2 the refractive streaks are now ~2.2× longer (a drop's path over ~7
  frames, like motion blur) so the filter builds them up, and get a thin solid core in a second draw pass (opaque,
  scissored: it writes motion vectors).
Rebuilt from his dumps with their winds (`artifacts/rain-gale-fixes.jpg`; `artifacts/rain-visible-under-taa.jpg`: gale
and wind 10, before vs now).

## D226 — World generation plan: tidy-up, modules, settlement and road stages (2026-10-27)
Tom: "read the terrain landforms plan against the code and bring me a short world-generation plan". Written as
`docs/WORLDGEN_PLAN.md`: `TerrainSampler.Sample` is one ~230-line function with 20 revision branches (9–16) and the
revision-12 landforms inside it; the plan side (`WorldPlan`: layout, macro raster with erosion, hydrology, climate,
biomes) is already split. Order of stages kept as the code has it — water last, so it carves through everything and
"water always wins" (the brainstorm put landforms after water). Steps: (1) tidy-up with no output change (fingerprints
bit for bit, speed measured); (2) module design shown to Tom first; (3) revision 17 = modules (dunes, mesas, spires the
first) + empty site and road stages, proved identical; (4) landforms one at a time, Tom's picks; then settlements and
roads as placeholders. Nothing built yet; questions for Tom in the plan.

## D227 — World generation step 1: the height pipeline split into stages, no visible change (2026-10-27)
Tom: "start step 1: tidy up the terrain code with no visible change, and show me the stages, tests and speed".
`TerrainSampler.Sample` (one ~230-line function with 20 revision branches) now walks nine stages: **Coast** (macro
raster, coastline wiggle) → **Sea** (ends the walk at sea; revision 16) → **Continent** (base height, shore ramp) →
**Detail** → **BiomeTerrain** (wetlands r11, landforms r12) → **Rivers** (r9, r13) → **Lakes** (r10, r15) → **Pools** (r11,
r12, r14) → **PlayerEdits**. Water stages and their helpers moved to `TerrainSampler.Water.cs`; dunes, mesas and spires
to `BiomeLandforms.cs` (the first of the landform modules to come); a table of stages and revisions at the top of
`TerrainSampler.cs`. Code moved, not rewritten: every expression in its old order.
* **Proof**: a new probe `--sample-hash` (Tests/WorldGen) hashes every field of `Sample` (height, land, mountain, detail,
  water kind, level, body, plume) over 5 grids × 4 detail levels for 5 world types × 2 seeds × 11 terrain versions
  (build-5 and preview-7 options, revisions 8–16): all 110 identical before and after. The 11 frozen fingerprint sets
  and the full suite pass (75 tests, 4.5 M checks).
* **Speed** (new probe `--speed`: 5 world types × 6 tiles of 128 × 128 at 1 m, one thread, best of 5): 1 158 ns per
  sample before, 1 172 after (~1 %). A first split passing one shared struct between stages cost ~2.5 %; plain values
  per stage, the stages marked for inlining and the sea path split out brought it to ~1 %; the rest is the river stage
  (it cannot be inlined: it uses stack memory).
Tom's answers to the plan's questions are in `docs/WORLDGEN_PLAN.md` (landforms before settlements; landform switches in
New world for every world type; world types reworked too, Azgaar's generator as a reference).

## D228 — Landform modules and the world types rework: design on paper (2026-10-27)
Tom: "go on with step 2: design the landform modules and the world types rework on paper, and show me before
building". Design in `docs/WORLDGEN_MODULES_DESIGN.md`, nothing built:
* **Two kinds of modules**: big landforms (plateaus, escarpments, calderas, gorges) shape the plan's macro raster
  *before* erosion and rivers, so rivers flow round, cut through or fill them; local landforms (dunes, mesas, spires,
  hoodoos, sea stacks) shape the ground per point before the water stages, as today. Reason: the scale decides whether
  water must react to the landform (big) or carve through it (local).
* **Placement rules** by Biome, Terrain, Water, Coast or a land-shape step; areas placed once and kept in a coarse grid
  so only modules present at a spot cost anything. Rock models for shapes a heightmap cannot hold; site hints (plateau
  top, cove, gorge crossing) feed the sites stage, so landforms come before settlements as Tom asked.
* **Settings** per module: amount (off … everywhere) and size, ordinary `gen.landform.<id>.*` parameters in a new
  *Landforms* group of New world for every world type; they travel in world arguments, saves and custom types.
* **World types** split into four parts the player can mix: land shape (heightmap template), landforms, climate,
  parameters; a type is a starting preset of the four. Existing 23 types unchanged (grouped as Natural / Classic / Your
  types); new shapes after Azgaar's list (volcanic island, atoll, Pangea, isthmus, old world, fractious, desert basin)
  later, their looks for Tom to tune.
* **Gap found**: world arguments never recorded the terrain revision ("current" follows the game), so saves already
  change terrain when a revision ships. Revision 17 records it (`gen.revision`); saves without it read as 16.
* Revision 17 = the frame only (dunes, mesas, spires as modules, empty sites/roads stages, plan hook, revision pinning,
  stage names on the loading overlay), proven identical to 16. Three questions for Tom at the end of the design.

## D229 — Terrain revision 17: the landform module frame and revision pinning, nothing visible (2026-10-27)
Tom approved the design (D228): "build revision 17 as designed: the module frame and revision pinning, nothing visible".
* **Revision pinning.** World arguments now carry `--revision=N` (new worlds, dumps' Reproduce lines, saves, the host's
  world sent to players); a save without it is read as revision 16 (every save before build 115 was made with 16 or
  older). Reason: "current" followed the game, so a new revision silently changed saved worlds. *Terrain version* gains
  **Build 114** (revision 16); a world loaded from its arguments keeps its revision, the next new world is current.
* **Modules.** `LandformModules.cs`: `LandformCatalog` (id, name, where, kind Plan/Ground, rule Biome/Terrain/Water/
  Coast/ShapeStep, revision), `LandformSetting` (amount, size), base classes `GroundLandform` and `PlanLandform`.
  Dunes, mesas and spires are now `DuneField`, `MesaLands`, `SpireRocks` (`BiomeLandforms.cs`), each reading its setting
  from `TerrainStyle.Landform(id)` (as designed below revision 17). Amount: dunes = share of dune fields among sand
  sheets; mesas = share of the land raised into table-lands (threshold moves .5 per unit: rare ≈ 0.6×, common ≈ 1.6×,
  everywhere = all of it on the test line); spires = cells holding a needle. Size scales spacing and height. At (1, 1)
  every expression adds 0 or multiplies by 1, so the ground is bit-identical.
* **Plan hook** before erosion (`WorldPlan.PlanLandforms`, empty: the first big landform brings its own revision);
  **sites and roads** as empty plan lists (`WorldSite`, `WorldRoad`) with their place in the pipeline marked (3b, 3c);
  **stage names**: `WorldPlan` reports its stages (land shape, big landforms, erosion/rivers/lakes, climate, biomes) and
  the generation overlay shows the current one (the hook for Tom's loading messages).
* **New world → Landforms**: amount (off, rare, normal, common, everywhere) and size (0.5–2×) per module, for every world
  type; ordinary `gen.landform.<id>.amount/.size` values (custom types, saves, multiplayer).
* **Proof**: `--sample-hash` — revision 17 equals 16 in all 10 cases, the 110 older cases unchanged; current
  fingerprints pass at 17 and are frozen again as *Build 114* (`terrain-build114.json`). New tests: each module off
  changes its own landform and no point outside its biomes (bit for bit); mesa amount orders the raised share; bigger
  dunes and spires give more relief; revision 16 ignores the settings; **water wins** with all three at everywhere and
  2× size (158 610 water points among the landforms keep their water; lakes and sea their exact level, rivers within
  1 cm — a tributary crossing another river's floor follows the ground, revision 13, here by 0.3 µm). Speed: 1 164 ns
  per sample (1 172 before, `--speed`).

## D230 — World types rework, part 1: Land shape apart from the type, grouped type list (2026-10-27)
Tom: "let's continue" after build 115, without answering whether the world types rework or the first new landforms
come first. Chose the rework's part 1: it is structure, not looks (no artistic call), and the new landforms are his
pick from an illustrated menu, which needs his answer anyway.
* **New world → World shape → Land shape**: "the world type's" (default) or any built-in type's layout of land and
  sea (`gen.shape`). The world keeps the rest of its type (parameters, climate, landforms; for saved custom types their
  own values). Shapes are stored by their place in `WorldRecipe.ShapeIds` (natural first, then classic): an append-only
  list, frozen by a test. A saved custom type bakes the shape into its profile (`gen.shape` is a shape key) and takes
  the shape's mainland rule.
* **The World type list is grouped**: Natural, Classic, Your types (separators; natural names without the
  "Natural · " prefix). Types keep their ids, so every existing world, save and Reproduce line is the same; selection is
  by type, not list position.
* Not here yet (later parts): climate and landform defaults per type (with the new shapes, for Tom to tune), Edit steps.

## D231 — The first 15 landforms and their order; docs/LANDFORMS.md (2026-10-27)
Tom picked 15 landforms from the illustrated menu (after talking with Noor), asked for an MD file about the landforms
and left the order to me ("the order I clicked is random, so feel free to choose your own order"). `docs/LANDFORMS.md`
is the living catalogue (what, where, play, build, status). Order by dependency, most play first: escarpments and
plateaus (the first big landform, proves the plan hook) → waterfalls and rapids → gorges and canyons → cirques with a
tarn (brings small mountain lakes, Tom's question) → hanging valleys → scree and boulders → sea stacks and arches (first
rock models) → headlands and coves → spits and lagoons → oxbows and terraces → alluvial fans → moraines and kettle lakes
→ salt flats → hoodoos and tors → karst sinkholes and springs. Caves are split off as their own later project (the
ground is a height field; caves need their own geometry). Not picked: passes (the roads stage), volcanoes (with a
*Volcanic island* shape), fjords (with sailing).
Then Tom: "we need volcanoes and fjords… the more landforms, the better. Even some fictional, fantasy-like". Added as
no. 6 fjords (after the U-shaped valleys they need) and no. 7 volcanoes and calderas (after small lakes, for crater
lakes); passes back as no. 17 (with the roads stage); karst moves to no. 18. A *Fantasy landforms* section lists
ideas for Tom and Noor to pick (floating islands, giant's stairs, crystal fields, titan bones, the great rift…).

## D232 — Terrain revision 18: escarpments and plateaus, the first big landform (2026-10-27)
Tom: "just let's do this" (landform no. 1 of `docs/LANDFORMS.md`). `Game/WorldGen/Escarpments.cs`, a `PlanLandform`:
* **Placement**: wandering lines (2 km steps, gentle bends) 20–70 km long, started on inland land off the mountain
  cores (land ≥ 0.6, mountain ≤ 0.3), kept inland on both sides, the plateau land for 60 % of its depth, 15 km from
  other escarpments; about one per 100 km × 100 km of land at *normal*, at least one per world. The face looks
  downhill (the plateau on the side the land already rises toward): facing uphill, a plateau dammed the land's water
  into deep lakes against the cliff and the lake fade erased the cliff (seen in the first tests).
* **Shape**: height 60–180 m × size, varying along; flat top for 55 % of an 8–20 km depth, then a gentle fall; ends
  ramp down over 18 % of the length (the ways up); the edge wobbles (90 m at 700 m, 260 m at 4 km).
* **Two parts**: the plan adds the step to the macro height *before erosion*, its face spread over 2.5 raster cells
  (a sharper raster step rang under the bicubic filter and left a trench along the foot); at walking scale
  `Ground` adds the difference to a steep face (~65°, 12 m + 0.45 × height wide), within 2.25 cells of the edge,
  scaled by how much of the step the eroded raster still holds there (valleys cut through the edge keep their floor).
  The sampler fades only *lowering* near lakes (a lake may end at the cliff's foot).
* **Revision 18**: revision 17 is frozen as *Build 115* (fingerprints `terrain-build115.json`, all 120 older
  sample-hash cases unchanged); *Terrain version* gains *Build 115*; switched off (amount *off*), revision 18 gives
  revision 17's ground. New test: 24 escarpments in 4 test worlds, 20 with a face steeper than 50°, 21 rising over
  30 % of their height, water stays above its ground; the existing lake-edge and water tests pass at revision 18.
  Speed 1 171 ns per sample (1 164 before). `--landform-probes` lists where they are.
* Seen in captures: the face reads as a long, even wall (straight top, uniform rock); ravines, buttresses and a scree
  apron would break it up — Tom's call.

## D233 — Escarpments broken up: ravines, buttresses, scree, varied face (2026-10-27)
Tom, on the even walls of D232: "add ravines, buttresses and scree to break up the wall, then show me again". All at
walking scale only (the plan's raster form has none of it, so rivers and erosion are as in D232):
* **Ravines and buttresses**: one feature (or none) per 260 m of edge, from the line's own seed: 40 % ravines — V-shaped
  notches 70–260 m back into the plateau (shallower for low faces), narrowing inland, their floor rising from the
  foot to 85 % of the height; 35 % buttresses — the edge juts 25–110 m toward the lowland over 70–210 m.
* **Face**: steepness varies along the cliff (0.6–1.7 × the face width over ~900 m), the rim varies by ±6 %.
* **Scree**: an apron along the foot, 22 % of the height at the cliff thinning out over 0.7 × the height; fans below
  ravine mouths reach 34 % and 1.2 × the height.
* Features fade out on coarse tiles (minimum wavelength 40–160 m). Tests unchanged and passing (19 of 24 faces
  steeper than 50°); current fingerprints unchanged (their grids do not touch a face).
* Seen in captures: buttresses and ravines read from the ground and from the air; the face itself is still sheer,
  evenly textured rock, ravines look like slots, the scree hardly shows against the grass — next tuning is Tom's call.

## D234 — Escarpments like real ones: caprock cliff over debris slopes, ravines of every size (2026-10-27)
Tom, on D233: "gentler, wider ravines, a more broken face, and scree that shows… They shouldn't look generic and
artificial". The even look came from one wall top to bottom and features at a steady rhythm. The walking-scale face
(the plan's raster form is unchanged, so rivers and erosion are as in D232) is now built the way escarpments form:
* **Caprock over a debris slope**: a short sheer cliff, 25–50 % of the height (varying along the edge, its sheerness
  too), over a long concave slope of fallen rock — about 40° under the cliff, easing out to the plain — furrowed by
  narrow gullies running downhill and roughened with rubble.
* **Irregular at every scale**: the rim is domain-warped (190 m and 320 m) on top of the line's own wobble; ravines and
  spurs are drawn per 200 m with skewed sizes (many small, few big: ravine depth 50–470 m), ravines bend as they cut
  back, are V-shaped and wider for deeper ones (18 m + 0.25–0.6 × depth), their floor rising to the rim, with a
  debris fan at the mouth; spurs jut 15–135 m.
* **Scree that shows**: the cliff and its slopes report how bare they are (cliff 1, debris 0.65, fading out at the
  foot); the sampler passes it on as mountain ground (`TerrainSample.Mountain`), so the existing shader gives the
  cliff rock and the slopes Noor's scree, and forests thin out there. No shader change.
* Tests pass (20 of 24 faces steeper than 50°, 22 rising over 30 %; water above its ground), full suite passes.
* Seen in captures: much less artificial on the badlands escarpment (Mountain kingdoms 42); the caprock band itself is
  still sheer, evenly textured rock, and in temperate forest the debris slopes stay mostly green.

## D235 — Terrain revision 19: no combs, fins or worm-like rills (2026-10-28)
Tom, playing build 116 (dumps 17:30:56–17:33:12): "a weird kind of formation… spiky and looks like a comb… some things
look too regular, kind of like a smooth sinusoidal wave". New tools found the causes (`--hillshade=` shaded relief at
1 m, `--transect=` heights along a line, both in Tests/WorldGen):
* **The comb was the mesas** (revision 12), brought out because the escarpment turned that ground into badlands: where
  the badlands fade out, the finished tiers were scaled down by the biome's strength — miniature 2–4 m steps along the
  contours. Revision 19: the biome's strength lowers the uplift itself, and only uplift above ~15 m is tiered.
* **Fins and cracks** across the plateau came from the escarpment's line: the nearest segment changes at each bend, so
  the position along the line jumped there, and every feature placed along it jumped too. Revision 19 blends the
  segments within 60 m of the nearest, each by its perpendicular distance to its own straight line (by plain distance,
  a segment the point lay beyond the end of flipped its side as the point crossed it — 30 m jumps).
* **The sinusoidal look**: the rills on the debris slopes were contour lines of smooth noise (they wandered like worms),
  and the finest wiggle of the rim bent every contour of the slope into wavy bands. Revision 19: straight rills
  downhill at irregular spacing (18–60 m apart, 5–14 m wide, smooth-bottomed, starting at different heights), the rim
  wiggle kept to two octaves on the slope, the fine roughness only as outcrops along the cliff.
* **Combs of teeth along the rim**: faces sheerer than the 1 m ground mesh can draw. Revision 19: the caprock face is
  at most ~75° (at least 4 m and 1.5 × the minimum wavelength wide), the lip and ravine rims round off with a finite
  slope (power curves were infinitely steep at their edge).
* Also: ravines are looked up within four places either way (a big ravine reaches 650 m along the edge; a smaller
  window dropped it and the ground jumped), the cut-off in front of the face covers the largest fan, a ravine's floor
  meets the debris slope at its mouth (it dug a pit below the cliff), ravine walls are rough and wander.
* **Proof**: new test "no combs, fins or cracks": at the comb, sudden 1.5 m steps on gentle ground 282 → 0; on the
  escarpments of 5 test worlds (19 spots, 160 m squares, mesas and spires off), one-metre spikes and notches over 6 m
  3 907 → 58. Revision 18 is frozen as *Build 116* (`terrain-build116.json`), selectable in *Terrain version*; all
  older revisions unchanged (120 sample-hash cases). Tom's four dumps re-captured at revision 19.
* The upright slab at 17:33:12 is not terrain (the ground there is flat): a rock outcrop model the ground cover places
  on rocky ground, which the cliff's edge now is.

## D236 — Wet sheen broken up: glints in specks, a soft sheen far away (2026-10-28)
Tom, on build 117: "the specularity of the terrain, especially when it's wet, looks kind of weird, like this big
specular spot. We'll need PBR materials for the terrain, I guess." Cause: the wet look by material (D212) gives each
wet ground one even gloss (rock 0.28, earth 0.48 roughness); beyond the reach of the ground's small bumps (they fade at
25–70 m) a wet patch is a smooth surface, so a low sun mirrored in it as one big copper spot. Quick fix first (Tom's
choice), PBR terrain materials planned later with Noor (and Tom's asset app):
* water sits in the surface's small hollows: gloss only where a pore noise (2.7 and 9.3 per metre) says so — 0.34
  roughness there, 0.62 between; beyond 20–110 m the gloss fades to a soft sheen (roughness at least 0.7); puddles stay
  mirrors.
* **Settings → Simulation → Wet sheen**: *broken up* (default) or *build 117 (even)* (the return point); passed to the
  terrain shader as `rain_now.w`.
* Captures (Mountain kingdoms 42, low sun, wet): the far spot is much weaker and broken; close wet grass unchanged.

## D237 — Asset spec for NoorMD's benches (2026-10-28)
Tom: "I'm making a new app that will help me to make assets… trees, rocks, and actually PBR textures" (NoorMD,
private, read-only for us: "just don't change anything there"); then "write the spec". Read from a read-only clone
(push disabled), nothing changed there. `docs/ASSET_SPEC.md` gains Part 1, what Thornwake needs from it; the original
scatter spec stays as Part 2.
* **Files and a manifest only** (the repository rule: other repositories are sources of ideas, never code); recipes
  committed beside the exports; looks arrive as a new switchable set, the old kept.
* **Terrain PBR**: the 16 ground layers in the shader's order (first eight to start), albedo / normal (Godot, Y up) /
  ORM / 16-bit height (low = where water collects, for wet hollows and height blending), 1024 px per 2 m tile,
  `ground_set.json`; rock looks for cliffs and boulders in the same maps.
* **Trees**: three levels (the game bakes its own impostors), GLB per level, `Bark` in bark material names, wind data
  kept in TEXCOORD_1 for later; the placeholder species most wanted.
* **Rocks**: stones, boulders, outcrops, scree packs, then landform models (sea stacks, arches, hoodoos, tors), with
  convex `COL_` collision and budgets.
* NoorMD writes its Godot import plugin into a project it finds: export as *Other* or outside Thornwake, so the plugin
  never lands in Thornwake's addons.
* Open for Tom: which look (realistic, stylized, pixel art), and texel density.

## D238 — Terrain revision 20: waterfalls, with a gorge below each (2026-10-28)
Tom: "let's continue" — landform no. 2 of `docs/LANDFORMS.md`. A river's surface follows the eroded raster along its
course (RefineSurfaces), so where it crossed a step the drop was spread over the raster's ramp (a kilometre or more):
no falls anywhere. `Hydrology.AddWaterfalls` (revision 20, before the confluence fixes):
* **Where**: a knickpoint — over 400 m the water drops at least 15 m (÷ amount) at a grade of 4 % or more, and 4 ×
  steeper than over the 2 km upstream; not within 800 m of a source with nothing above it (mountain streams near
  their source stay cascades: a first try gave falls up to 647 m there). A typical 512 km world: 100–260 falls, half
  over 30 m, median 30–40 m.
* **How**: the water keeps its level to the lip, drops 85 % of the steep stretch there (at most 120 m × size; a steep
  first window is trimmed back), then runs in rapids carrying the last 15 % to where the river was; a plunge pool
  (deeper by a quarter of the fall, at most 10 m, 1.5 × as wide) for 40 m. Reach ends, confluences and lakes are
  untouched; every reach still descends (no new rise: test) and the stretch's last point keeps its level (the first
  full suite caught a rise of 0.2 mm where rapids were pushed below it at sea level: no falls whose foot is within
  0.5 m of the sea), and a lake's outlet gets no fall before its course leaves the lake (it keeps the lake's level
  there, revision 15). `Hydrology.Falls` lists them.
* **The gorge**: with the water below the land, the river's valley sides (floodplain up to 4 × the height above the
  water, ≤ 260 m) carved a funnel hundreds of metres wide with radial streaks. In a fall's stretch (`Hydrology.Gorge`,
  from 60 m above the lip, fading out over the last 30 %) the sides are steep walls (about 70°), and the bank
  irregularity is off (on a tall wall each small shift of the bank drew a step).
* **Settings**: New world → Landforms → *Waterfalls* (amount: how steep a step must be; size: the highest fall and
  the pool). Terrain version gains *Build 117* (revision 19, fingerprints `terrain-build117.json`); 140 older
  sample-hash cases unchanged.
* **Seen in the game** (Balanced 42 at 150813, 10426; Mountain kingdoms 42 at −222795, 48817): a white fall at the head
  of a narrow gorge. The gorge walls are even, layered cliff rock — breaking them up belongs to no. 3 (gorges and
  canyons); spray and white water wait for the water shader rework.
* Test: 495 falls in 3 worlds, none over 120 m; 34 of 36 drop over half their height within 30 m of the lip; 1 116
  water points along their gorges, none with ground above the water.

## D239 — Terrain revision 21: gorges and canyons, gorge walls with ledges (2026-10-28)
Tom: "let's go back to terrain" — landform no. 3. Measured first (`--gorge-stats`): rivers seldom run deep below flat
high ground (the plan's erosion carves wide valleys): 10–50 stretches over 500 m per world, the longest 3.7 km. So
canyons are made as antecedent rivers make them (`Game/WorldGen/Canyons.cs`, built in the plan after the rivers are
final):
* **Where**: stretches of 3–10 km (× size) on rivers with ≥ 150 km² catchment and a grade under 1 %, inland (land
  ≥ 0.5), off the mountains (≤ 0.3), no lake within reach, 20 km apart; about one per 180 × 180 km of land (one per
  512 km world, 5–6 in a 2,048 km one).
* **How**: the land beside the river is raised into a plateau 60–180 m (× size, ±20 % along) for 600–1,500 m each
  side, fading out over 1.5–2.5 km; the ends open out over 1.2 km. The raise goes under the walking-scale ground
  (base height); the river keeps course and level and its channel cuts through with gorge walls (the waterfall gorges'
  narrow sides, D238), and tributaries crossing the plateau cut side canyons the same way. Rivers, lakes and the sea
  unchanged (test: 10 canyons, water level unchanged at every one, water above its ground across them).
* **Walls** (gorges below falls too, from revision 21): the wall line wanders (4 m at ~23 m, 10 m at ~95 m) and steps
  into 3–5 ledges (flat treads, steep risers; the count changes along), how layered rock weathers.
* **Settings**: New world → Landforms → *Gorges and canyons*. Terrain version gains *Waterfalls (rev. 20)* (not in a
  build); fingerprints `terrain-r20.json`; 150 older sample-hash cases unchanged.
* Seen in the game (Balanced 42 at −66075, 115589): a river between stepped rock walls ~130 m high with grassy
  ledges. Open: the ledge bands run very evenly along the wall; small teeth where wall pieces meet.

## D240 — Terrain revision 22: no false canyon cliffs, no pools on cut-down ground (2026-10-28)
Tom, build 118 (dump 21:59:22, Balanced 42 at −64484, 113867): white strips on a wall by a canyon — "puddles, or a
different biome, like small ponds?" They were wetland pools (the canyon floor there is marsh), but the wall was not a
river's: the canyon's raise fell from 73 m to 9 m within 25 m. Revision 21 faded a canyon's ends and varied its depth
by the position along the river; a meander set the canyon's end beside its middle, the position jumps between them,
and the raise drew a straight 60 m cliff with no river at its foot (steepest slope 4.17; pools on the flat marsh below
it read as strips on the wall). Revision 22:
* the ends fade by the distance to the canyon's two ends (1.5 km) and the depth wanders by noise over the ground, so
  the raise can only change gently (steepest slope 0.20; new check in the canyon test);
* no wetland pools where a river has cut the ground down by over 2 m (valley sides, canyon and gorge walls), measured
  against the ground as the river stage sees it (its relief damped near rivers: big landforms there are not a cut —
  counting them first lost 15 ponds with every landform at its largest).
* Revision 21 frozen as *Build 118* (`terrain-build118.json`, selectable in *Terrain version*); 160 older sample-hash
  cases unchanged. Tom's dump view at revision 22: an open forest plateau where the false wall stood.

## D241 — Terrain revision 23: cirques with a tarn (2026-10-28)
Tom: "cirques and tarns" — landform no. 4, and his earlier question about ponds high in the mountains (a plan lake
needs ~2 km², 8 m depth and a share of the land, so none were this small). `Game/WorldGen/Cirques.cs`, built in the plan
after the rivers are final:
* **Where**: high mountain ground (mountain share over 0.35, height over the lowland plus 30 % of the mountain height),
  on a flank (grade 0.12–0.8), mostly facing north (−Z, away from the sun: chance 0.25 + 0.75 × northness), no river
  within the radius + 300 m, no lake, 2.5 radii apart; one per 10 × 10 km of such ground (12–36 in a 512–768 km world,
  84–127 in a 2,048 km one).
* **Shape**: radius 250–650 m (× size), wider across the slope than up and down it and lobed by noise (a first round
  dish looked machined); a dish-shaped floor 6–18 m below the lip's level within 55 % of the radius; the back wall at
  slope 1.3–1.9, the front 0.25–0.45; the mountain's own rock comes into the walls from their foot upward (all at once
  it stepped the wall's foot into a ledge; on the floor it lifted it 40 m above the water), the floor has ±3 m of its
  own; a rock bar 0.5 m over the lip's level closes the floor in where the real ground beside it would dip lower.
* **The tarn**: still water of its own (drawn as a pond) within the floor, 2 m below the lip's level (more than the rim
  blend's 1.5 m dip). The plan's rivers and lakes are unchanged (the cirque doesn't touch the raster).
* Test: 93 cirques in 4 worlds, all 40 checked hold a tarn; 243,685 tarn points, all over lower ground, none with dry
  ground below the water beside it (the first tries leaked at 17 and 14 points: the rim blend, then the downhill side).
* Settings: New world → Landforms → *Cirques with a tarn*. Terrain version gains *Canyons fixed (rev. 22)* (not in a
  build, fingerprints `terrain-r22.json`).
* The bowl is carved after the biome's own landforms (mesas, dunes, spires), so its tarn wins: carved before them, a
  mesa at its largest raised a tarn's floor 67 m over its water (the "water wins" test caught it).
* Not yet: the tarn's outflow stream (the plan's rivers start lower), snow and scree in the bowl (the look is the
  biome's).

## D242 — Terrain revision 24: glacial troughs with hanging valleys (2026-10-28)
Tom: "Okay, let's do it" — landform no. 5. A hanging valley needs a main valley far deeper than its side valleys, and
the plan's rivers never make one: of 94–147 side reaches much smaller than the river they join (balanced, mountainous,
continental 42), the main valley lies 5–8 m lower across the junction (median; 77 m at most). So the main valley is cut
down as a glacier cut it — `Game/WorldGen/Troughs.cs`, placed in the plan after the canyons and cirques:
* **Where**: a stretch of river followed downstream across junctions, 3–8 km (× size), dropping 40 m or more (at most
  8 % grade), in the mountains (mountain share 0.15 at its middle), the land 300 m beyond the floor standing 50 m or
  more over it on both sides, away from lakes, cirques, canyons and other troughs (15 km); one per 25 × 25 km of
  mountain ground (3–5 in a 512–768 km world, 32–39 in a 2,048 km one).
* **Shape**: the course averaged over ±400 m (a glacier's valley is straighter than the river winding over its floor
  now; following the bends rippled the walls); a flat floor 300–700 m wide (wider where the bends need it, ±20 %,
  narrowing over the last 1.5 km) 1.5 m over the water; walls steepening over 120 m to slope 1.3–2 (a U), their line
  wandering ±25 m, a rounded shoulder (blended over up to 30 m), rock on the walls; 85 % of the walking-scale relief
  taken off the floor (a biome's knobs and mounds stay). The ground goes under the walking-scale relief, like the
  canyons' raise.
* **Water**: the floor falls 85 % of the stretch's drop at the head (160 m at most × size; the lip, up the
  amphitheatre at the head, can stand higher) and runs at an even grade to the old level at the end. Every river the
  trough takes in runs at the floor's level from its lip (the first point where the trough lies below its water):
  the main river falls in at the head, side rivers fall from their hanging valleys; falls over 8 m get a plunge pool
  and a notch down the wall (a gorge). Waterfalls the floor takes in are removed. Refused when a river would leave the
  trough lowered or a lake is near; rivers still strictly descend and meet at junctions; the network and lakes are
  unchanged. Trough falls are listed by the troughs (`Troughs.Falls`), not with the waterfalls module's falls.
* Test: 23 troughs in 4 worlds, 15 falls from hanging valleys, 18 at a head; lines across the floors within 12 m
  (80 % of points); no new rise in any river, no junction apart. Speed 1 223 ns per sample.
* Settings: New world → Landforms → *Glacial troughs, hanging valleys*. Terrain version gains *Build 119*
  (`terrain-build119.json`).
* Not yet: a lake on the trough's floor (moraine-dammed), the waterfall's spray; fjords (no. 6) are troughs reaching
  the sea.

## D243 — Terrain revision 25: no trough fall from a river rising just above it (2026-10-29)
Tom, build 120 (dump 17:28:48, Balanced 7319 at −90333, 36355): "looks awesome, except for that suddenly starting
river" — a hanging valley's river began 70 m before the lip and fell into the trough at once. It was a source: the
plan's rivers begin where enough land drains to them, already 5 m wide (31 km² there), and a start beside the fall
showed as water out of nothing at the wall's edge. Revision 25 refuses a trough when any river it takes in rises less
than 800 m above where the trough lowers it (side rivers and the main river at the head alike). That trough is gone in
revision 25 (Balanced 7319 gets one at 53627, −142425 instead, its hanging valley's river longer than 800 m above the
lip); 18 troughs in the 4 test worlds (23 before), 11 falls from hanging valleys. Also refused: a trough whose
lowering, carried on downstream, would take a river to within a metre of the sea (one did, in Vast 7319, below it). Test: no fall from a river within
750 m of its source (the lip is a point before the first lowered one). Revision 24 frozen as *Build 120*
(`terrain-build120.json`, selectable in *Terrain version*).
Not changed: every river source still starts 5 m wide; a source fading in from a trickle would change rivers everywhere
(ask Tom first).

## D244 — Terrain revision 26: fjords, a first version (2026-10-29)
Tom: "let's go with it" (landform no. 6), then, shown the first draft's low banks: "I will rely on your expertise in
this." Fjords are troughs (D242, same module, `Troughs.cs`) that reach the sea:
* **Where**: the last 6–18 km (× size) of a river reaching the sea with 50 km² or more draining to it, up the bigger
  branch at each junction, up to where the river stands 400 m (× size) over the sea, at least 3.5 km; hilly on both
  sides (60 m over the sea 400 m beyond the floor); away from troughs (8 km), canyons, cirques and lakes (under the
  raised walls too); one per 60 × 60 km of mountain ground (1–2 in a 512–768 km world, 5–7 in a 2,048 km one).
* **Floor**: a dry valley floor at the head (the river falls in from the amphitheatre, 150 m at most — the first
  draft's heads stood up to 470 m over it) rising inland at up to 3.5 %; the head's shore after 15–55 % of the length;
  80–220 m (× size) deep a quarter of the length on; a sill a quarter as deep at the coast. Floor 500–1,000 m wide,
  walls at slope 1.6–2.4; the line runs on 1.5 km out to sea so the walls don't close round the mouth.
* **Walls raised**: the worlds' coasts rise gently from the sea (with the land as it was, a fjord had 40–60 m banks,
  and asking for 300 m walls found no place for one), so each fjord raises its own mountains, as canyons raise their
  land: 300–600 m (× size, ±35 %) within 0.6–1.4 km (±60 %) of the floor's edge, fading out over 4–7 km (an even band
  drew a raised block), and over the last 800 m to the coast (sea cliffs); rugged mountain relief easing in toward the
  walls. Rivers crossing the raised land cut gorges (as tributaries do through a canyon's land).
* **The sea**: where a fjord takes the ground (with its relief) below the sea, the sampler returns the ocean there and
  ends the walk, as at the coast; rivers the fjord takes in are lowered to the sea's level at most and stay level
  there (the descent rule already allows water at the sea's level).
* Test: 5 fjords in 4 worlds, every point along them from 40 m deep to the coast is the sea; walls 150 m or more over
  the sea at the middle; no river rising. Settings: New world → Landforms → *Fjords*; *Terrain version* gains *Troughs
  fixed (rev. 25)* (`terrain-r25.json`).
* **A first version, to be reworked** (Tom, 2026-10-29: "kind of randomly placed in the forest area ... I want fjords
  to be more interesting to explore"): see docs/LANDFORMS.md no. 6 — fjord coasts in cold mountain country, several
  branching fjords, varied ground along them. Known: open-sea waves run up the fjord; the biome is whatever the climate
  gives (the first one stands in a swamp at 14 °C; climate is worked out after the landforms).

## D245 — Terrain revision 27: fjord coasts (2026-10-29)
Tom on revision 26: fjords "kind of randomly placed in the forest area ... I want fjords to be more interesting to
explore", then "Rework fjords now". Fjords now come as fjord *coasts* (`Troughs.PlaceFjordCoasts`):
* **Where**: a stretch of the coldest coast — a coastal cell among the northern 30 % (north is −Z, colder), 25–45 km
  (× size) round it, with three or more river mouths; one per 350 × 350 km of land (1–6).
* **A coastal range in the plan**: the plan's own height raster (and mountain share) is raised there — 500–900 m
  (× size) in ridges and peaks a few kilometres apart, from 0.5 km inland to full by 3 km, fading out 10–28 km inland
  and toward the stretch's ends, away from lakes — after the rivers, before the climate and biomes. So the climate
  sees mountains (the first coast: taiga at 5 °C, where revision 26's fjord stood in a swamp at 14 °C), the ground is
  mountain relief with rock, and the rivers run in deep valleys. (Revision 26 raised each fjord's walls on the ground
  only, a block the climate never saw.)
* **Several fjords**: every river mouth there with 20 km² or more draining to it, biggest first, 3.5 km apart: 8–22 km
  up the river (to where it stands 300 m over the sea), 100–300 m deep, a sill at the mouth, a floor 500–900 m wide,
  walls at slope 1.8–2.6; a river rising gently comes in without a fall. Refused fjords retry shorter and narrower (a
  river rising just above a fall into it refused most of them, D243): 3–4 fjords a coast.
* **Side arms**: up to two tributaries joining a fjord where it is 30 m or more deep become arms 3–9 km long, their floor
  meeting the fjord's.
* **Islands and skerries**: clusters of rocky islets up to ~10 km off the coast (the sea stage raises the sea floor
  over a noise threshold, in patches; knobs and clefts on them), none in a fjord's channel out to sea (they closed
  mouths off in the first try).
* Test: 4 coasts in 4 worlds, all north of the middle, all with islands; 13 fjords and arms, the sea all along them;
  25 of 26 walls 150 m or more over the sea; no river rising. Speed 1 209 ns per sample. *Terrain version* gains
  *Fjords first (rev. 26)* (`terrain-r26.json`).
* Not yet: calmer water in the fjords (the open sea's waves run up them), ledges and terraces on the walls (farms,
  harbours), tree heights that vary much more (Tom: after the terrain is finished), the world map drawing the islands
  (it shows the plan's raster).

## D246 — Terrain revision 28: volcanoes and calderas (2026-11-01)
Tom: "Yes, please" (landform no. 7). `Game/WorldGen/Volcanoes.cs`, a big landform (like escarpments) run on the plan's
raster before erosion, so rivers form on the volcanoes and run down them:
* **Where**: one per 160 × 160 km of land (at least one; 16 at most): 1–4 in a 512–768 km world. Inland (land 0.6 at the
  middle, 0.35 all round the foot); two in three beside mountain chains (their shoulders), the rest on the plains; apart.
  Three in ten are calderas.
* **Cones**: 900–2,200 m (× size) over the land, slopes 1 in 4–6 on average, concave (steep near the top), the outline
  wandering ±6 %; a crater 250–600 m (× size) across 80–200 m deep, a lake in six of ten (its own still water, drawn as
  a pond, 40 % of the crater's depth over the floor: closed in by the rim); 18–30 gullies down the flanks (noise lines
  first drew hundreds of thin cracks); 3–6 lava flows, lobes 6–15 m thick widening downhill, bare rock.
* **Calderas**: broad shields 500–1,100 m high, 9–16 km round; a caldera 2.5–5 km (× size) with cliffs 250–500 m deep, its
  outline wandering ±10 % (a first one was a drawn circle), its rim breached on one side; the basin is a plan lake
  spilling through the breach, its river leaving there.
* **Built on a level base**: each volcano replaces the land under it (the land's mean height round its foot plus its
  shape, whole within 75 % of its radius): added onto the mountains' relief, a cone was lost in it and a caldera's floor
  drained away through it. Less mountain share on its slopes (smoother than the mountains, rockier toward the top).
* **The raster and the ground**: the raster takes the volcano without its crater; at walking scale the ground adds the
  exact shape minus what the raster holds of it (sharp summit, crater, caldera cliffs), the gullies and the flows.
* **The hydrology** (only when a world has calderas, so earlier revisions are unchanged): a caldera's rim resists
  erosion (it cut the rim through where the basin overflowed), and a caldera's floor is always a lake (the share of
  the land kept as lakes went to bigger basins and its basin was filled flat). Without these, 2 of 7 calderas held a
  lake; with them, all.
* **Biome**: the volcanic biome (already in the content, its "volcano" feature never built) is drawn onto every volcano
  out to just beyond its foot.
* Test: 5 cones, all standing over 60 % of their height above their foot; 3 calderas, all with a lake; 4,555 crater lake
  points, none with dry ground below the water beside it; all volcanic in the middle. Settings: New world → Landforms →
  *Volcanoes and calderas*. *Terrain version* gains *Build 121* (`terrain-build121.json`). Speed 1 261 ns per sample
  (1 209 before).
* Not yet: smoke, heat, hot springs and obsidian (gameplay); a volcanic island land shape; lava flows that follow the
  ground rather than straight down the cone.

## D247 — Terrain revision 29: volcanoes tuned (2026-11-01)
Tom: "Tune first", then all four proposals: lava flows that follow the ground, taller and bolder cones, less regular
gullies, more varied calderas. Revision 28 stays selectable (*Volcanoes first (rev. 28)*, `terrain-r28.json`).
* **Lava flows** are traced once the plan is final: from a vent below the summit down the steepest way over the plan's
  ground with the volcano's exact shape (with some momentum and a waver), round obstacles, widening downhill, spreading
  where the ground flattens and stopping there, at the sea or after 2–7 km (× size); lobes 150–350 m wide at the vent,
  6–15 m thick, lobed edges, bare rock. (Revision 28's ran straight down the cone over whatever lay there.)
* **Cones**: 1,200–3,000 m (× size; the tallest stand over the 2,700 m snow line), slopes 1 in 3.5–5, steeper toward the
  top (power 2.2–2.8). Three in ten have a collapsed side: a horseshoe amphitheatre cut into the summit (18 % of the
  radius), its floor sloping away downhill so it opens on the low side, its head a steep curved wall, 20–35 % of the
  height (a first wedge cut along two radial lines looked machined); no crater lake on those.
* **Built on a tilted base**, fitted to the land round the foot (least squares on 16 points), blended out from 60 % of
  the radius to its foot: a level base cut a moat into a slope in the mountains. A caldera's floor stays level inside its
  rim (tilted, one basin drained over its low side).
* **Gullies**: 16–26 of different depths (some fading out) and lengths (40–75 % of the radius), wavering more, with a
  second, shallower set between them lower down (an even starburst before).
* **Calderas**: cliffs 350–700 m deep; a wider breach (a narrow one was a slot); four in ten with an old, worn rim (its
  height wandering by a third of the depth, gentler walls); 45 in 100 with an island cone (400–900 m round, a small
  crater at its top) standing 30–150 m over the lake's real level (set once the hydrology has made the lake: from the
  rim as planned, the lake settled higher and drowned the islands). The lake fills all of the floor below its level (the
  plan lake reaches only round its raster cells; a deeper floor beyond them lay dry below the water, the lake ending in
  a squarish outline).
* Test (6 worlds): 7 cones, all over 60 % of their height above their foot; 6 calderas, all with a lake filling the
  floor; 1,094 crater lake points closed in; all volcanic in the middle. Speed 1 316 ns per sample (1 261 at revision
  28: the sample tiles crossing volcanoes pay for their exact shape, gullies and flows).

## D248 — Terrain revision 30: volcano detail (2026-11-01)
Tom on build 122: "Maybe we could add some more details to the volcanoes so they are not as smooth ... I'm not sure",
then "Yes, add detail" to the proposal. The silhouettes held; close up, the middle and lower slopes were one soft surface
(the gullies were 10–30 m on slopes kilometres long, and the mountains' rugged relief had been taken off the
volcanoes, D246). The volcanoes stay where revision 29 put them (the cinder cones draw from a stream of their own):
* **Cinder cones**: 3–7 on a cone (half on the flanks, 45–90 % of the radius out, half round the foot), 2–5 on a
  caldera's shield outside the rim; 300–700 m round, 50–150 m high (× size), a crater in the top; on land.
* **Ravines and knife ridges** high on a cone: 9–14, 70–140 m deep on a 2 km cone (scaled by its height), with rocky
  ridges 25 m high between them, from below the crater's rim (never through it: a lake would run out) to 45–65 % of
  the radius; 40–90 m first barely showed from the foot through the volcanic haze.
* **Old lava fields**: hummocky, blocky ground (ridged noise over 140 m, a few metres high, bare rock) on the lower flanks
  and round the foot, in patches; the traced flows get a blocky crust.
* **Rougher lower flanks**: the mountain share on the volcano rises from 0.08 near the top (smooth ash) to up to 0.35
  low down, in patches over 5 km (rough all round, it drew a rugged ring round the cone).
* **Rock outcrops** along a crater's rim and a caldera's cliffs (up to 30 m).
* Revision 29 frozen as *Build 122* (`terrain-build122.json`, selectable in *Terrain version*). Speed 1 359 ns per
  sample (1 316 before: the sample tiles crossing volcanoes).
* Next (Tom): glowing molten lava, later eruptions — a look of their own (emissive lava, heat shimmer, smoke, night
  glow), his call.

## D249 — Build 122's terrain restored; the whole test suite again (2026-11-01)
* **The test runner stops at its first failure.** After each generator change the frozen "current" fingerprints fail
  first (expected), so since revision 27 the "full" runs never reached the tests after them; only filtered runs
  followed. Now: record, then the whole suite to its final pass line, before every commit.
* **Build 122 restored.** Revision 30's cinder-cone call went between `if (revision >= 29) TunedShape(...)` and its
  `else if (v.Caldera)`: at revision 29 the old (revision 28) shapes then overwrote the tuned ones. Caught by the
  *Build 122* fixture after commit c58acbf; the call now comes after the whole chain. Build 122's terrain (and revision
  30's, which never took the broken branch) reproduce exactly.
* **Lake share**: since revision 28 a caldera's lake is kept beyond the share of land the erosion's lakes may cover
  (3 %); one world reached 3.03 %. That is the design (D246): the test now measures the erosion's lakes only. (Counting
  caldera lakes into the budget instead let a small high mountain lake in whose deepest cell lay 62 m above its water
  under the walking-scale relief — dropped.)
* **Pools with every landform at its largest**: 3 wetland pond points of 160,297 lose their water (from revision 29 on,
  where the volcanoes moved the rivers): beside a river, mesas at their largest reshape its floodplain (the ground 2.4 m
  lower) and revision 22's guard (no pools on ground a river cut down, D240) refuses the 12 cm pond there. A pool is the
  biome's own water, not the plan's: the test keeps rivers, lakes and the sea exact and lets at most 1 in 10,000 pool
  points move. (Two tries at revision 31 — the guard measured without the landforms, then without only what they
  raised — either refused every fen pool or still lost 2 points: dropped, the generator unchanged.)
* **Tests that compared with an older revision**: the volcanoes (revision 28) reshape the river network, so the waterfall,
  canyon, cirque, trough and fjord tests now compare with the same world with that landform switched off (the
  waterfall test crashed on a reach list of another length). The trough floor check measures the middle half of each
  line within 45 % of the floor's half width, under 20 m (biome knobs, narrow stretches and low valley sides read as
  rough floors in the new troughs); water at the sea's level may stay level in it too (fjords).

## D250 — Terrain revision 31: active volcanoes and glowing lava (2026-11-01)
Tom: "I'm really curious about the lava and what it will look like, so please do that" (eruptions later). A look of
its own — shown to Tom in captures, switchable (*Lava*, `fx.lava`: off leaves the lava fields as dark rock).
* **World (revision 31)**: 45 in 100 cones are active (their own random stream: nothing else moves). An active cone's
  crater holds a lava lake instead of water — a level surface 30 % of the crater's depth over its floor (the ground is
  raised to it) — and its first 1–2 traced flows are fresh. `Volcanoes.LavaAt` says how molten and how crusted the
  ground is: the lake molten; a fresh flow molten in a channel down its middle (a fifth of its width) and crusted
  across, both cooling along it (a third as hot at its end). Revision 30 frozen as *Build 123*
  (`terrain-build123.json`).
* **Game**: `LavaMap` bakes `LavaAt` round the nearest active volcano (within 20 km of its foot) into a 1,024² texture
  over 16 km (about 16 m a pixel) on worker threads, like the wind map; the terrain shader draws it (globals
  `lava_map`, `lava_frame`). An orange light (900 m) hangs over the lava lake.
* **The look**: the melt churns slowly (two noises drifting), yellow-orange where hottest, deep orange-red cooler; a
  near-black crust floats on it in irregular plates (cells warped by noise at two sizes — plain cells drew a honeycomb
  like floor tiles) with glowing seams; a flow's crusted band shows glowing cracks. First try glowed 3–8× and blew out
  to white even by day: now 0.9–2.7× on open melt, 1.3× on cracks. Far away (from 600 m to 3 km) the hot ground glows
  as a whole, so a flow reads as a red streak down the cone at night from 8 km (the 25 m channel vanished under a
  pixel from 6 km).
* Test: every active cone has a level lava lake (no water) and a fresh flow on its flank (3 in 6 worlds).
* Not yet: smoke and a glow over the crater seen from below the rim, heat shimmer, eruptions (Tom: later), lava that
  hurts.

## D251 — The lava's look reworked, lights over the lava (2026-11-01)
Tom on the first captures: "the lava shader will need some more work so it doesn't look like Voronoi was just slapped
onto this. About the glow, it's not lighting up surrounding area that much."
* **No cells**: the crust and its cracks come from warped signed noise (`lava_fbm`, four turned octaves; the coordinates
  warped by more of it): the melt shows along the zero lines of a slow field — rifts that wander and branch, wider
  where the melt is hotter, with an incandescent edge — and the crust is crazed by the faint glowing zero lines of a
  faster one; the crust's own shade varies. Slow drift and churn keep it moving.
* **Lights**: glowing ground lights nothing round it in this renderer, so `LavaMap` hangs orange omni lights over the
  lava — over the lake (energy 3.5, 1.4 km) and every 300 m along the fresh flows (4 × heat, 500 m), the 12 nearest
  the camera lit, no shadows. Godot's omni light falls off as distance^−attenuation: at 1.2 a light 300 m away gave the
  crater walls 2 % of it; now 0.35 (lake) and 0.45 (flows). The lake's light also lights the haze over the crater (fog
  energy 1.2; 3 turned the whole sky red).
* Night captures: the crater's walls glow red round the lake; a flow lights the flank beside it.

## D252 — The lava flows (2026-11-01)
Tom: "it looks good. Should it flow a bit?" It churned in place. `Volcanoes.LavaFlow` adds which way the lava moves —
down a fresh flow's line (its speed the flow's heat), out from the lava lake's middle (0.3 at the shore: its crust
creeps from the upwelling to the edges) — and `LavaMap` keeps it in the map's b, a channels. The shader moves the
lava's fields along it, up to 2.5 m/s in a flow's molten channel and 0.8 m/s on its crust, with two copies half a
10 s cycle apart cross-faded (a flow map: it moves on for ever without stretching); the crust's shade moves with it.
Terrain unchanged (fingerprints, Build 122, the volcano test).

## D253 — The lava after Noor's notes (2026-11-01)
Tom sent the captures to Noor ("maybe we could test that idea"). Noor: the lava hugs the ground and the night is right,
but "I'd love to see some broader molten areas, with darker cooling crust floating over bright orange material ...
bright yellow-orange lava where the flow is fastest, dark red along the cooling edges, black crust forming irregular
islands, occasional cracks revealing molten material underneath, heat distortion"; and "nearby lava should
illuminate surrounding rocks with a softer orange glow. Not uniformly, though!"
* **Broader melt**: a fresh flow's molten channel is half its width (a fifth drew thin lines), brightest in its middle.
* **Colour across**: yellow-orange where the melt is hottest (its middle), dark red toward the cooling edges.
* **Crust islands**: on a flow's melt, black crust floats in irregular islands (from the rift field), more of them
  toward the edges and downstream; the crust's fine cracks glow. The lake keeps its rifts.
* **Light on the rocks**: flow lights every 150 m (300 before), 15 m over the lava (25), falling off as distance^−0.5
  (energy 4.5 × heat, 450 m); 0.8 lit only a few metres round each. The nearest three cast shadows, so rocks beside a
  flow throw irregular shadows. 16 lights (12).
* Heat shimmer: not yet (a screen effect of its own, with its own setting — next).

## D254 — Lava that lives, not a slid texture (2026-11-01)
Tom: "can something be done so it doesn't look like only the texture is being moved?" The pattern slid along at one
speed and never changed. Shader only (TerrainBody.gdshaderinc):
* **Shear**: speed 0.2–3.2 m/s by how molten (graded across a flow since D253): the middle runs, the edges creep, the
  crust tears between them.
* **The crust re-forms**: a second, time-changing warp makes the cracks wriggle; the islands grow and melt away in a
  slow field that stays put while they slide through it.
* **Surges**: pulses of hotter lava down a flow (~4 m/s, a few hundred metres apart, irregular) widen the molten channel
  and glow brighter; the heat throbs here and there on its own.
* **Relief**: the crust islands stand up from the melt in the shading (within 600 m), so lights catch their edges.
* Burst captures 3 s apart: the islands change shape, the flow shears, the core shifts.

## D255 — Heat shimmer over lava (2026-11-01)
Noor's last point (D253), Tom: "Okay let's go." `HeatShimmer.gdshader`, a full-screen pass in front of the camera
(like the lens drops), setting *Heat shimmer* (`fx.heat_shimmer`, on), drawn only within 12 km of an active volcano:
* each pixel's ground point is rebuilt from the depth and looked up in the lava map; the pixels up to 8 % of the
  screen above lava take it too, fading upward (the hot air in front of what lies behind; 8 steps, jittered — 4 drew
  bands); gone past 1.5 km;
* the picture is wobbled by rising noise at two sizes, up to ~0.45 % of the screen where hottest.
* It copies the opaque picture, so it draws first of the transparent passes (render priority −128): drawn last, it laid
  that copy over the game's haze passes — brighter bands above the flow (a test with the wobble at zero showed it).
* Difference image (on − off): only the flow and the air just above it change.

## D256 — Build 124's first package: the lava light in a cloud, its cost (2026-11-01)
The packaged build at the lava-lake launcher, with Tom's weather on: the crater (2,280 m) sat inside the cloud layer
(base ~2,260 m) at night, and the lake's light (fog energy 1.2) turned the cloud into a red wash hiding the lava; 14
FPS against 19 with lava off. The captures had switched the weather off. Now: only the lake's light lights the haze,
at 0.3 (a soft red glow in the cloud), the flow lights none; only the nearest flow light casts shadows (three: six
scene renders each). 22 FPS there. The lava launchers calm the weather for their session (`--set`, never saved).

## D257 — Lava as its own surface, like the water (2026-11-01)
Tom, three dumps from build 124 (21:58:42 the lava lake, 21:59:45 a flow's end by day, 22:01:08 beside a flow at night):
"Lava up close needs more details. Sometimes you can see ground texture. I was thinking we would have something like
water is, just with different properties and different flow speed ... different vertex shader, so it actually flows
like rivers." The lava was painted onto the terrain from a 16 m map: blurry blobs up close, the ground texture showing
through, grass, stones and trees standing in it.
* **The sample**: `TerrainSample.Lava` (0 … 1, how much lava covers the ground; `Volcanoes.LavaAt`). Heights are
  unchanged: no new terrain revision.
* **The sheet**: `TileBuilder.BuildLava` builds a mesh over the lava on the tile levels up to 4 (~2 km round the player),
  0.25–0.6 m above the ground, its edge vertices tucked 0.5 m under it like a bank; per vertex how molten, how crusted,
  how covered and which way it moves. `Lava.gdshader` draws it: heavy, slow swells rolling down a flow (vertex shader);
  a ragged, lobed edge; the look of D250–D254 per pixel; close up, grain in the crust, rare fine veins, small skin flakes
  drifting on the melt and streaks stretched along the flow; cracks a fixed few pixels wide at any distance (a width in
  noise units drew glowing worms a metre or two wide); deep orange at its hottest (yellow-white burned out by day).
* **The terrain** under the lava is dark rock only well inside it, and glows only beyond the sheets (from 1.5–2.5 km, a
  red streak down the cone at night, 2.6×). Flow lights 7.5 × heat: the terrain's own blurred glow beside a flow, which
  had lit the flank, is gone.
* **Nothing grows in lava**: plant cover and the rocks and logs props are zero on lava vertices (no grass, plants, stones
  or logs); `Vegetation.ForestDensity` is zero there (no trees).
* Tom's three dumps rebuilt from their Reproduce lines: no plants or trees in the lava, sharp edges, no ground texture.
* Speed: the sampler asks every point about lava, behind a quick reach check (`Volcanoes.NearLava`: active volcanoes'
  middles ± radius and longest flow). Measured side by side the same hour: build 123 1 441, build 124 1 480, now 1 478
  ns per sample (the machine ran ~10 % slower than at D247–D248, whose figures are not comparable).
* The lava lake (Tom's 21:58 dump: soft blobs): plates of crust with melt in narrow seams between them (rifts and their
  glowing edges edged by the field's screen-space change; the flows' broad ones filled the gaps between the plates), and
  rare open pools where it churns hottest.

## D258 — Lava: cracks that ride with the crust, and a gas plume (2026-11-01)
Tom: "Keep working on lava".
* **Cracks**: the crust's fine glowing cracks used the same time-warped noise as the melt, so they reshaped every second
  (boiling). They now ride with the crust (a fixed warp, moved only by the flow like the rest), two crossing sets meet at
  junctions, and a mask cuts them into segments. Whole, they formed closed rings that read as contour lines on a map.
  The rare fine veins drew the same rings and are gone.
* **The plume** (`VolcanoSmoke.cs`, `VolcanoSmoke.gdshader`; setting *Volcano smoke*, `fx.volcano_smoke`, on):
  * 150 puffs of Tom's smoke texture, 60–200 m across, rising for about a minute to a few hundred metres from the
    crater's rim (`Volcanoes.CraterRadius`). Released inside the crater, they hid in it.
  * They bend off with the wind, white-grey and thinning as they go.
  * They are world-space GPU particles with a visibility box of their own. CPU particles reported an empty box and were
    culled.
  * They are lit by the scene. At dusk and night their base glows dull red from the lava, fading out within a fifth of a
    puff's life.
  * The glow is gated by the real sun's elevation (`sun_true.w`). `sun_dir_world` follows the moon at night, which had
    switched the glow off.
  * The glow is at 0.55: at 5× it read as a ball of fire floating over the summit, and left on by day it tinted the
    white plume orange.
  * Soft where it meets the ground. The proximity fade is guarded against the sky's zero w, which made whole puffs
    vanish.
* No terrain change: `CraterRadius` only reads the plan.

## D259 — Lava flows spill from the crater and run downhill (terrain revision 32) (2026-11-02)
Tom's two dumps (17:05, 17:06): the flowing lava "on a weird angle ... in real life, it would slide from that crater";
holes through a flow's end. (No, the lava is not simulated like the water: the flows are lines the generator traces down
the ground once, the movement is the shader's.)
* **Down the fall line** (revision 32, all traced flows): the trace kept 60 % of its direction every 40 m and wavered up
  to 0.35 rad, so the persistent waver held the flows some 30° across the slope. Now on a steep flank the pull to the
  steepest way is 0.85 and the waver at most 0.04 rad; where the ground flattens the pull drops to 0.35 and the waver
  rises to 0.12 rad, so flows meander only on gentle ground.
* **From the crater**: an active cone's fresh flows leave the lava lake over the lowest stretch of the rim within 60° of
  their direction, through a notch cut in the rim (`TracedFlows`): steep walls, its lava's surface at the lake's level
  falling 4 m per 100 m, the lobe's thickness cut out below it (or the lava rose where the lobe came in); the flow is
  0.45 of its width there, widening below the rim. Before, they began on the flank beyond the rim.
* **Revision 31 frozen** as *Terrain version → Build 125* (fixture `terrain-build125.json`, a copy of the current one
  before this change; builds 124 and 125 both had revision 31).
* **Cover apart from heat** (`Volcanoes.LavaFlow` returns how much lava lies on the ground, however cool): the sheet's
  ragged edge used the crust's heat, a third at a flow's end, and ate holes all through it. Plants and props keep off the
  whole flow too (look only; heights unchanged, all revisions).
* **A cooling flow crusts over** (`Lava.gdshader`): little melt is no open lava, only rifts and cracks — at a fifth
  molten it spread a dim red sheet over a flow's whole cooled end.
* **Flow noise (test)**: Tom pasted a canvas_item lava shader he liked. A canvas_item shader can become a spatial one: only
  its coordinates change (the point's metres from the volcano, drifting down the flow, instead of the pixel's place on
  the screen) and its colour goes out as emission. `LavaNoiseFlow.gdshader`, setting *Lava → glowing, flow noise
  (test)*, with a seamless per-texel noise (`WorldStreamer.LavaNoise`; a smooth one drew flat orange). It is
  third-party code: its licence is to be checked before it stays. Tom liked it, asked for it to "flow in proper
  direction", "some of those black spots", "mix both ... the middle of previous lava was brighter orange", "flow slower"
  and the spots flowing "at different speed":
  * its drift runs down each flow (the original drifted one fixed way), two copies half a cycle apart cross-fading so it
    never shears; 1.2× (3× was too fast); the lake's melt only churns (an outward drift growing from its middle stretched
    the noise into rings);
  * black crust rafts ride on the melt at their own pace (0.9 m/s at full speed, slower than the melt), their own 30 s
    cycle (at 8 s they faded in and out), more where it has cooled, plates on the lake; not turned along the flow (the
    turn drew stair-steps at the mesh's triangle edges);
  * the hot middle of a flow bright yellow-orange as in `Lava.gdshader` (0.9; 1.3 burned out close up), the pattern
    showing through.
  * **Taken out again** the same day (Tom: "go back to the previous one, even though I like this one"): the code looks
    like a port of a Shadertoy shader, whose default licence (CC BY-NC-SA) does not allow a commercial game, and its
    source and licence are unknown. The game keeps `Lava.gdshader`; the test stays in history at `de2854c`. What Tom
    liked (the churning veined melt, rafts at their own pace, the bright core) is an idea to write afresh, not code to
    keep.
* Tool: `--lava-transect=<profile>,<seed>,<x>,<z>[,<revision>]` — the lava round a point, the rim, each fresh flow's line
  and transects through the nearest active volcano. `Volcanoes.FreshFlowLines`.

## D260 — The veined lava, our own (2026-11-02)
Tom: "Yes, write our own" — the look he liked in the flow-noise test (D259) without its code. `LavaVeins.gdshader`,
setting *Lava → glowing* (Tom: "Default + build 126"; it took the place of *glowing* so a saved choice gets it too, the
earlier look is *glowing (build 125)*, `Lava.gdshader`):
* **Veins**: five octaves of ridged value noise (ridge cubed: thin bright lines), each turned its own fixed way (on one
  grid the ridges lined up into squares) and carried down the flow at its own speed (1.4 m/s at full speed, finer octaves
  up to 2.4×: the melt shears and churns), warped by a field that sways in place (its offset in noise space circles
  slowly: no drift one fixed way). Two copies half a 10 s cycle apart cross-fade, so it never shears apart; the lake's melt
  only churns.
* **Colour by contrast**: dark red between the veins, orange on them, yellow on the brightest in the hot middle; the
  middle brighter (1.5×), the cooler margins dim but veined. (Lifting the whole middle drew a flat yellow glare.)
* **Black crust rafts** at their own pace (0.9 m/s, a 30 s cycle), more where it has cooled, plates on the lake, the melt
  brighter round their edges; they stand up in the relief.
* The sheet's swells, ragged edge, rim, far glow and relief as `Lava.gdshader`. Cost: some 35 value-noise lookups per
  pixel, on the lava sheets near an active volcano only.

## D261 — Lava that hurts (2026-11-02)
An open item since the lava came in (D250). `WorldLab.UpdateLavaBurn`, each PC for its own player, as with a falling
tree (D113):
* **Where**: `Volcanoes.LavaAt` under the player, on foot (not flying), within 1.5 m of the ground (a jump over it is safe).
  The world's lava, not the look: it burns whatever *Lava* draws (the same for every look and every player).
* **How much**: the melt `40 × Smooth((molten − 0.05) / 0.45)` health a second (on a flow's hot middle, molten 0.88:
  100 → 15 in two seconds, then death and a new start — measured), the crust 2.5 × crust a second (a quick crossing
  hurts; a walk down a cooled flow does not end well). In real seconds, so it burns with the clock paused too.
* **Feel**: a camera shake (stronger on the melt), "The lava burns you! Get off it." / "The crust is hot through your
  boots." every two seconds, and a `LAVA underfoot` log line with the values. The lava's heat counts as a fire's
  warmth (up to 40 °C) for the body.
* With *Hunger and cold* off nothing harms the player (as a falling tree): only the message and the shake.

## D262 — The volcano's smoke: puffs that fade, a bigger ash column (2026-11-02)
Tom: the puffs "disappear abruptly. They should probably fade out over time", then "smoke from a volcano should be
bigger, denser, and have more color variance" (with five photos of ash columns: brown-grey cauliflower billows, dark
undersides, white steam among them).
* **Why they popped**: the particles' colour ramp (alpha 0.85 → 0) never reached the shader's `COLOR` (a debug run drew
  `COLOR.a` near 1 to the top of the plume), so every puff stayed whole to its end. And `INSTANCE_CUSTOM.y` is the
  particle's age as a 0–1 fraction, not seconds: the shader divided it by 55, so its night glow never faded up the plume
  (the whole column glowed red). `VolcanoSmoke.gdshader` now draws the fade from the age: in over the first 5 % of a
  puff's life, 0.95 → 0.85, then away over its last half (smooth).
* **The column** (`VolcanoSmoke.cs`): 260 puffs (150), 150–260 m growing to 2.6× (60–110 to 1.8×), rising at 14–22 m/s
  (7–11), from a 150 m sphere, 22° spread, 75 s (55): roughly twice as wide and high. Denser: alpha from the texture's
  `pow(a, 0.75)`.
* **Colour**: each particle slot its own shade (hashed `INSTANCE_ID`): 20 % white steam, 45 % brown ash and 35 % grey
  ash, each from dark to light; warmer just over the lava.
* **Billows**: a normal bulging toward the camera from each puff's middle (turned with its spin), so the sun lights one
  side; darker underneath (AO by the normal's height).
* **Night**: the red glow underneath, dimming up the column, gone by three quarters of a puff's life (a fifth, as D258
  meant, left the night plume almost unseen), stronger on the puffs' undersides.
* Return point: *Volcano smoke → on (build 126)* = `VolcanoSmokeBuild126.gdshader` with the old particle numbers. Cost:
  more and bigger transparent puffs (overdraw near the volcano); build 126's is the lighter option.

## D263 — Scree and boulders: terrain revision 33 (2026-11-02)
Tom picked landform no. 8 next (docs/LANDFORMS.md). Scree as part of the terrain, where the generator knows the walls
(as the escarpments' debris slopes, D232), and the game's look and scatter from a new `TerrainSample.Scree` (0–1):
* **Gorges and canyons** (`TerrainSampler.GorgeWall`, the walls of both since revision 21): a concave talus apron at the
  foot — ~20° at its toe to ~45° at the wall, about 35° on average — holding the lowest 15–40 % of the wall's height (more
  in fans every couple of hundred metres), at most 60 % of the wall's run; the wall above stands steeper by as much and
  starts a quarter of the way into its S-curve (from its flat start it left a ledge on the talus). On the test canyon:
  16–19 m of talus over ~35 m under a 110 m wall. The river stage reports the winning wall's talus (a thread-static
  value: the profiles' optional parameters would have needed threading through every call).
* **Glacial troughs and fjords** (`Troughs.Carve`): the U's foot is already concave (a talus line from the floor stayed
  above it for 100+ m: buried, the U was gone), so fans of debris up to 30 m deep where a noise over 260 m is high, their
  toe 25–70 m out over the floor. Profile written out so the slope only rises from the floor into the wall: the fan's own
  slope peaks at the wall's foot and eases off over 60 m no faster than the U steepens (ending sharply, or as an S-curve,
  it left a 25° bench); never above 70 % of what the trough cut (a shallow trough's fan stood 7 m over its rim). Scree
  on the fans and the wall's foot only (up to 150 m up turned a shallow trough's whole green wall to rubble).
* **Escarpments**: their debris slopes report scree from revision 33 (the terrain is unchanged).
* **The look**: scree goes to the terrain shader in UV2.y below 0 (the edit amount above it; a dug spot wins): rubble in
  the biome's rock colour, Noor's scree up close, on any slope under the bare rock (the mountain scree band starts at
  35°; fans lie at 10–30°); plants thinned to a fifth on it. Mountain share 0.65 there, so no forest (as the escarpments).
* **Scatter** (`GroundCover`): stones strewn thick on scree (pick-up stones, level 0), rubble of rocks and boulders over
  it (3.5 m cells, levels 0–1); **erratics**: huge boulders four times as often in the cold biomes (taiga, tundra, arctic,
  alpine, fen: glacial country and moors), out in the open — from revision 33 on (props now four values a vertex).
* Not yet: cirques (talus would run into the tarn: water wins, so it would shrink it), mountain walls in general (no wall
  line to measure from; the shader's slope-band scree stays there).
* Return point: *Terrain version → Build 127* (revision 32, fingerprints frozen in `terrain-build127.json`). Tool:
  `--scree-transect=<profile>,<seed>,<x0>,<z0>,<x1>,<z1>,<n>` (revision 32 against the current), `--canyons=<profile>,<seed>`.

## D264 — The volcano's smoke stays on the volcano (2026-11-02)
Tom's dumps 21:49:07 and 21:49:18 (build 128): the ash column stood beside the volcano, "kind of behind", and jumped
from place to place. The plume's particles were in world space (`LocalCoords = false`), which in this game is scene
space: when the scene's origin shifts (every ~1.5 km the player travels; his dumps: (-126400, 28032) → (-124864, 28224))
the emitter is moved back over the crater but the puffs already in the air stayed at their old scene positions — the
whole column carried off by the shift, new puffs starting over the crater. Now local to the node (it stands still in the
world: moving it at a shift moves its puffs too). Test flag `--extra-rebase` (with `--extra-yaws`): the origin jumps
1.4 km back and forth between burst shots, the player staying put; before the fix the column jumped 1.4 km each shot,
after it stays on the crater.

## D265 — The land's biomes climb the volcanoes: terrain revision 34 (2026-11-02)
Tom: "can volcanoes spawn in the jungle biomes? Would be nice to have volcanoes everywhere and not only in this biome."
They already could: volcanoes are placed by the land (65 % on mountain shoulders, the rest on open land; one per
160 × 160 km of land, at most 16), whatever the climate. But since revision 28 the volcanic biome was painted over each
whole cone to just beyond its foot, so every volcano looked as if it stood in the volcanic biome. Tom chose to let the
surrounding biome climb the lower slopes (as rainforest climbs most of the way up tropical volcanoes):
* **BiomeMap** (revision 34): the volcanic biome keeps an active cone to 75 % of its radius (fresh ash and lava), a
  quiet cone's upper 40 %, a caldera's inner half (rim walls and floor), fading over 15 % of the radius; the land's own
  biome below (jungle, temperate forest, taiga, tundra, badlands… by its climate). `Volcanoes.Cones()` gives each
  volcano's kind and activity.
* On the test worlds: halfway down every quiet cone and most calderas the biome is now the land's (taiga, temperate
  forest, tundra, badlands); active cones unchanged to well below halfway. None of the test worlds has a volcano in the
  jungle; the change is the same there. Capture: Archipelago, seed 7319, the cone at -175000,-69000 from 9 km south —
  forest up its lower slopes, bare volcanic rock and snow above.
* **Trough floors scoured of biome landforms** (found by the trough test): badlands and needle rocks now reach down a
  caldera's flank onto a glacial trough's floor (Continental, seed 7319, 31375,-8391), and their spires and mesas stood
  37–54 m on it — added after the trough flattened the floor's relief. From revision 34 the trough flattens the biome's
  landforms as it does the rest (to 15 % on the floor).
* The biome map shapes walking-scale terrain (roughness), so it is a terrain revision. Return point: *Terrain version →
  Build 129* (revision 33; fingerprints frozen in `terrain-build129.json`). Tool: `--volcano-biomes=<profile>,<seed>`.

## D266 — Sea stacks and arches: terrain revision 35 (2026-11-02)
Tom picked landform no. 9 next. The first landform of rock models, not ground (docs/LANDFORMS.md: "placeholders
first, art later"):
* **Where** (`Game/WorldGen/SeaStacks.cs`, from `TerrainSampler.SeaStacks`, placed the first time asked: ~50 ms on a
  worker): plan coast cells where the land 1.5 km inland stands 60 m or more over the sea and the sea lies open in front
  (nine tenths of 25 points out to 20 km, ±30°); sites 8 km or more apart, about 6 % of the qualifying cells (Balanced
  7319: 544 cells, 33 sites, 137 rocks). At a site: the shore found by walking out to the first sea, then 2–7 stacks
  40–350 m out along 800 m of coast, about as high as the cliff behind (55–105 % of the highest ground 100–400 m inland,
  the far ones worn lower; 22 m where the shore itself is low), radius a fifth to two fifths of the height; now and then
  (40 %) an arch, its legs along the coast so the opening faces the sea (with its legs one behind the other going out,
  it read as a lump from the sea). Each on a seabed 1.5–30 m deep with sea at eight points round it. Their own random
  stream; *Landforms → Sea stacks and arches* sets amount and size.
* **The ground is unchanged** (revision 35 has revision 34's heights: its fingerprints equal; still a revision so the
  worlds of builds 130 and before do not grow stacks; *Terrain version → Build 130*).
* **The models** (`SeaStackView.cs`, placeholders): a stack is rings of 16 points every ~3 m from 3 m under the seabed
  to its top — jagged by noise, wider in the water, undercut at the waterline, stepped in strata every 5–9 m, tapering
  over its top quarter to a grassy dome; an arch is a rock tube (12 points round, stouter toward the bottom) swept up a
  leg, over a stretched half circle and down the other. Flat-shaded in the rocks' material, the biome's rock colour and
  look. Drawn within 12 km, solid (their faces as a trimesh, both sides) within ~1 km, placed against the scene origin
  whenever it moves (D264).
* Test: in the sea with sea all round, apart, placed the same twice, the ground revision 34's (964 rocks, 77 arches in
  four worlds). Tool: `--stacks=<profile>,<seed>`.

## D267 — Sea arches as worn rock, not a tube (2026-11-06)
Tom on build 131's arches: "Those arches don't look good ... they don't look natural." They were a tube of even
thickness swept over a half circle: symmetrical and regular, like a horseshoe stuck in the sea. Real ones are a block of
cliff with a hole worn through it. `SeaStackView.ArchSurface`, the generator's numbers unchanged (no new terrain revision):
* **The shape** is a solid (signed distance): a block narrowing upward, one leg stout and one slight (which one by
  chance), its top sloping off to the slight leg; a hole off the middle, leaning, with a flatter roof, a third of the
  height or more of rock over it; everything bent by slow noise so no line is straight and no curve true.
* **Worn**: vertical joints cut in, tilted beds as ledges and as bands of paler and darker rock, the waves' notch, 2–5
  fallen blocks in the water at its feet; grass only on the open top, a dark wet band just over the sea.
* **The mesh**: surface nets on a 1.5–2.5 m grid (a tube of rings cannot hold a hole in a block), flat-shaded like the
  stacks. Measured at 1–1.7 m cells: 17–20 thousand triangles and ~0.4 s each, so all rocks are now built on a worker and go
  in one a frame; the coarser final grid has fewer (not measured again). Stacks are ~600 triangles and unchanged.
* This is the meshing Tom's voxel idea needs (docs/LANDFORMS.md), though not yet a voxel layer: a fixed model, not
  part of the ground, not diggable.
* Return point: build 131 (`3e43997`) has the tube arches.

## D268 — Sea stacks as worn rock, and the rock's look (2026-11-06)
Beside the rebuilt arches (D267) the stacks looked like thimbles, all alike. Tom agreed to rework them. The generator's
numbers are unchanged, no new terrain revision:
* **Four kinds**, by chance (`SeaStackView.StackModel`), as solids meshed like the arches: a flat-topped tower with sheer
  sides (40 %), a spire narrowing in steps (22 %), a broken crown split by a cleft and lower on one side (20 %), a low stump
  barely over the waves, 14–34 % of the height the generator gave and wider (18 %). Blocky in plan, turned its own way,
  narrowing in ledges, worn and with fallen blocks as the arches; green only on open tops above the spray (not on spires
  or stumps).
* **Colour**: 1.45 × the boulders' stone, as the cliffs behind: they stood nearly black before them.
* **The texture** repeated every 4 m (right for a boulder) and drew rows of little triangles over rocks 50 m tall, like
  knitting. `Rock.gdshader` got `tile` (default 4: boulders unchanged) and `second_tile`; big rocks use 19 m and, turned, 5.9 m.
* **Beds** at least three mesh cells tall with smooth steps (as tall as a cell they zigzagged), bands one colour across a
  quad, wider than the cells.
* **A hole right through a stack**: flipping each triangle by its own normal turned folded ones inside out; the back
  faces are culled, so one such triangle let the view through the whole rock. Facing now comes from the grid.
* Return point: build 131 (`3e43997`). Open: foam and breaking water round their feet (a water job); collision untried in play.

## D269 — One unzipped package per build (2026-11-06)
Tom: "drop saving one of the packages ... it's filling up my hard drive and I actually only need one. And we don't need to
zip it." Each build used to leave two game copies (`dist/pkgN`, then the folder unpacked by the join test in
`dist/Preview-N`) and the zip again in 25 MB parts: over 500 MB a build. From build 132: one folder, `dist/Preview-N`, the
game unzipped with its launchers beside it; no `pkgN`, zip, parts or `JOIN.cmd`. The parts were for moving builds through chat
and GitHub's size limits, and Tom plays from this disk. CLAUDE.md updated. (A build for someone else can be zipped when asked.)

## D270 — Headlands and coves: terrain revision 36 (2026-11-06)
Tom picked landform no. 10 next, and set the order for the rest: foam waits for the water rework (separate ocean, river
and lake shaders, today's styles kept selectable), which comes after the landforms that change where water meets land
(this one; spits, sandbars and lagoons; oxbow lakes and river terraces; alluvial fans). The inland ones can follow it.
* **Where** (`Game/WorldGen/Headlands.cs`, placed in the plan): stretches of coast 4–10 km in radius, 3 km or more apart,
  clear of every river mouth (900 m), every lake (twice its round radius + 1.5 km), rivers near the coast, fjord coasts and
  volcanoes: water wins (checked by a straight line along the coast alone, two river mouths on curved island coasts slipped
  through, and a point's rock raised dry ground at 47 m over a lake, the spot of Tom's dump 182351: the tests caught both). Balanced 7319: 36 stretches, 91 points. *Landforms → Headlands and coves* sets amount and size.
* **The coastline** moves in the coast stage, the same way as its fine wiggle (metres through the land's gradient): a noise
  along the stretch's own direction says point or cove, so points reach straight out, 280–700 m, and coves 160–420 m in,
  rounder and wider; fading out toward the stretch's ends.
* **Points** are rock (Tom: "rougher points first"; with gentle knobs they were grassy domes with a cliff at the foot, the
  land's walking-scale relief fading out toward the shore): a low shelf at the waterline, cliffs on a jagged line rising to
  18–60 m, ridged crags on top, bare on the cliff band and in patches over the top. The patches report as scree (rubble
  ground, stones, few plants): the terrain draws bare rock only on slopes, and on the tops they stayed grass.
* **Coves**: the ground let down to a low beach rising 3 %, back to the land's height ~500 m in.
* **Sea stacks** stand off about half the points (their own streams).
* Tools: `--headlands=<profile>,<seed>`; `--coast-map=<profile>,<seed>,<x>,<z>,<across>,<revision>,<file.ppm>` draws a shaded map
  from above (a high camera washes out in haze). Note for captures: a small island's sea floor falls past 1 km within 2 km of
  the shore, and fly height counts from it.
* Return point: *Terrain version → Build 132* (revision 35; fingerprints frozen in `terrain-build132.json`).

## D271 — Spits, sandbars and lagoons: terrain revision 37 (2026-11-06)
Tom picked landform no. 11 next. `Game/WorldGen/Spits.cs`, placed in the plan; only the sea stage changes: land stays land.
* **Where**: flat coasts with a gentle sea floor (under 40 m of water 1.5 km out, the land low behind), the coast straight
  enough all along, well clear of river mouths (1.5 km), lakes, headlands, fjord coasts and volcanoes. About 5 % of the
  qualifying cells (Balanced 7319: 2441 cells, 20 sites). `docs/LANDFORMS.md` also has them across river mouths: left for
  later, a river's mouth is the risky case (water wins).
* **Three kinds**: a spit (45 %) growing 1.8–5.5 km from the shore along the coast, curling back at its tip, the bay behind
  it open toward the tip; a barrier (35 %) joined to the shore at both ends, an inlet left in it, a lagoon behind; a sandbar
  (20 %) offshore, broken into shoals, mostly awash.
* **Measured from the plan's coastline**: a ridge's place is the plan's land value over its gradient (smooth), not the
  detailed coast, whose fine wiggle would bend it at every scale. No list of coast points is needed, and it stays parallel.
* **The ridge**: 1.3–2.3 m above the sea with small dunes, 45–95 m half-width to the point it is under water. **The lagoon**:
  1.2–3.2 m deep. Still sea water, so ocean waves run in it: the water rework can calm it.
* Test: each kind present; sand where the sea was, none over 5 m; shallows behind; land and river ends exactly as without
  them. Tool: `--spits=<profile>,<seed>`.
* Return point: *Terrain version → Headlands (rev. 36)* (`terrain-r36.json`).

## D272 — Rocks on cliff faces, and no grass strips down them (2026-11-08)
Tom's dumps 214200 and 214234 (build 133): a headland's cliff, 30–60 m nearly vertical, "because of the polygons, it looks
weird", "cover that up with some 3D rock ... find that sharp edge and generate some rocks ... natural". He chose rocks on
every steep face first (rock walls built per cliff later).
* **The strips**: a wall that tall is long thin triangles from its lip to its foot, and the shader took rock or grass from
  the corners' smoothed normals, upward at the lip: thin strips of grass all down the face. Now a triangle steeper than
  ~57° is rock whatever its corners say (`TerrainBody.gdshaderinc`, the face's own normal from screen derivatives).
* **Cliff rocks** (`GroundCover.Rocks`, kinds 5–10): near a face (the ground 4 m either way differs by over 6 m: a sheer wall
  is a strip a metre or two wide on the grid, and points that had to land on it mostly missed), the wall is measured from
  its lip to its foot along the way down; where it is a cliff (8 m or more, steeper than ~50° overall, so not a steep
  hillside), rocks sized to it, one per ~25 m up it, about one per its own width along it, each standing half out of the
  face, a fallen block at its foot now and then. The rocks are worn blocks built like the sea stacks
  (`SeaStackView.CliffBlock`, three shapes; icosphere lumps looked stuck on), in the big rocks' material. Level 0 tiles
  (2.2 m cells, ~850 triangles a block) and level 1 (walls over 15 m, 4.4 m cells, about a quarter of that). No shadows (they
  sit in their cliff's), no collision (the cliff collides). The old small slabs stay at level 0.
* **Cost**, measured at 1920×1080 at Tom's spot: blocks at 1.3 m cells, a rock per cell, levels 0–2 — 16 FPS; at level 2 the
  coarse ground made every steep mountainside a wall (36,000 rocks, ~30 million triangles): 39 FPS against build 133's 60.
  As built: 60 at both of Tom's spots (the cap, so the headroom is not known), ~3,600–6,800 rocks there.
* Return point: build 133 (`7290b59`). Next asked by Tom: his `CliffRock_Texture.png` on them (512², pixel art, lit from
  above: for the sides; not seamless as it is).

## D273 — Tom's cliff textures, rock colour, green on the cliffs (2026-11-08)
Tom on D272's cliff rocks: "they look awesome", then "small plants, small bushes, maybe some roots sticking out of the
rock ... flat planes with a texture", "the rocks are too dark, too brown ... break the blandness", and his own textures:
`CliffRock_Texture.png` and five more in `ArtKit/Textures` ("homemade").
* **His textures** in `Assets/Terrain/Cliff/*_tiled.png` (512²): the five ArtKit ones were 1024² with every pixel doubled
  and a 3-pixel frame, so halved and the frame cut; all six made seamless (a half-shifted copy blended over their edges:
  his seams were 10–17 grey levels). On the sides of big rocks only (sea stacks, arches, cliff rocks: their light comes
  from above), every 14 m, as one texture array; each of the biome's six rock looks has a first and a second texture, and
  each rock takes one by a slow noise over where it stands, so whole stretches share one. Sandstone country (desert,
  badlands, savanna) has the pale granite first and the sandstone second: all sandstone drew hot orange-red cliffs over the
  whole savanna. Their colour at 45 % (at full, the sandstone burned).
* **Less brown, less bland**: on big rocks 85 % of the biome's tint taken out (the textures bring the colour), each cliff rock
  its own shade (±18 %) and warmth, pale lichen in patches (now and then orange), dark streaks where water runs down.
* **Green on the cliffs** (level 0, with the cliff dressing; flat cards and the bog shrub's leaves): a small bush on a cliff
  rock's top ledge, grass or moss hanging over its front edge, roots out of the face beside it (more where it is wooded); as
  much as the place grows plants, none under the spray.
* **After Tom's look** ("I like the direction", but the canyon's texture "a little bit too contrasty", "on the cliff, the
  sharp edge is still visible", "the rocks are covering the waterfall"): each texture's contrast toned (his cliff rock to
  55 %, mossy 70 %, the rest 85 %); a rock across the lip at 70 % of the cliff rocks' cells, half in the top and half over
  the face, standing a few metres above the edge, a bush or moss on it now and then — these stand on walkable ground, so
  they collide (a box inside the block; kinds 11–13); no cliff rock where a river runs on the lip, the face or the foot
  within 30 m either way along the wall (12 m missed falls beside 35 m rocks).
* Then Tom: the lip rocks "too big ... stick out a little bit too much" (the bottom and middle of the cliff fine): two or
  three small rocks along each cell's stretch of the edge (1.4–3.5 m tall, flat, leaning out over the face), their tops
  0.4–1.5 m above the edge. Better, but the edge still shows between them: rocks alone do not hide it.
* Cost: 60 FPS at 1920×1080 at Tom's headland, the gorge, the stacks (the cap). Return point: build 133 (`7290b59`).

## D274 — Headland cliffs rounded over at the top: terrain revision 38 (2026-11-08)
Tom: "the top edge, the sharp edge, doesn't look all that good" — rocks along it (D273) did not hide it. He chose to round
the cliff tops. Where the headlands' stretches move the coastline the walls come from three things, so all three:
* **Moved out** (the points): the land's height follows the land value, which rises very fast where the coast was pushed
  out — sheer walls 30 m high within 18 m of the sea, a flat top behind (most of Tom's dumps). **Moved in** (coves, between
  points): the sea cut into land tens of metres high. Wherever a stretch moved the coast (weighted by how far, 60 m to full),
  the land is now capped by a rounded cliff of its own height: `h = 2.5·S(c/5) + (H − 2.5)·(1 − (1 − u)³)` plus ridged
  roughness on the shoulder, u = c over a run of 0.25·H + 5 m, full as soon as the coast moved 15 m; the shoulder bare rock.
  (A first run of 0.6·H + 8 m, weighted to full only at 60 m, made a smooth grassy ramp that broke the cliff while other
  stretches kept their edge — Tom: "way too smooth ... while there are still sharp edges".)
* **The points' own rock** (`Headlands.Relief`) rises by the same tight curve (before: full height within ~8 m, a knife edge).
* The cliff rocks and their lip rocks (D272–D273) now sit on that shoulder.
* Seen at Tom's spots: the near cliffs roll over into the top; a cliff further off still shows a straight edge (the crags'
  ridged noise makes sharp crests of its own). Other generator cliffs (canyon walls, escarpments) are not rounded yet.
* Tool: `--scree-transect=…,<revision>` compares any revision. Return point: *Terrain version → Build 133* (revision 37,
  `terrain-build133.json`).

## D275 — Rocks closed, solid, sized to needles, six shapes, auto-smooth (2026-11-08)
Tom on build 134: the rocks "were things that we were missing ... more interesting and beautiful", and dumps 122339–122749:
* **Holes into the rocks**: the cliff blocks were meshed on a grid ±15 m round a block up to ~10 m wide plus worn sides;
  surface nets leave no face where the shape reaches the grid's edge, so some had holes Tom looked into. Grid ±19 m; the
  stacks' and arches' solids now closed below their foot (open, the uneven seabed showed into them).
* **Walking into a rock** on a face (they stood well out from the colliding cliff): every cliff rock now collides near the
  player, a box a little inside the block (before, only the lip's).
* **The needle rocks**: sized to the wall's height, a slender needle got a cap wider than itself. Now each rock is no wider
  than the wall runs either way (measured along it at mid-height, up to 40 m), and no taller than 2.2 × its width.
  Then Tom: "sometimes they feel like they should fall off": on a needle or a narrow spur (the wall under ~24 m across) no
  rocks at all now, only a block fallen at the foot now and then.
* **More rock formations**: six block shapes instead of three — two blocks, stepped in ledges, wider at the top (an
  overhang), split by a cleft, rounded — each its own seed; slabs come from thin instances of them.
* **Rock shading** setting (`fx.rock_shading`, *Lighting and effects*): smooth (auto-smooth as in Blender: faces within 50°
  of each other share a normal at their corners, sharper edges stay crisp; the default) or faceted (as before). All rock
  meshes rebuild in place when it changes. On these textured rocks the difference is small: the texture carries most of the
  look.
* Not done here: the rounded water over a waterfall's lip (dump 122648): the river's water sheet follows the bed over the
  lip, a dome. Left for the water rework (D270's order), noted in HANDOFF.
* Return point: build 134 (`1d6a12a`).

## D276 — Ambient occlusion that shows; crevice shadow baked into rocks (2026-11-08)
Tom: "is there no ambient occlusion in the game? ... when they're close to the ground or touching the ground, there should
be some kind of shadow in crevices." SSAO was on, but with a 1.5 m radius (rocks are tens of metres) and only darkening the
sky's light (`SsaoLightAffect` 0): outdoors by day the sun carries the light, so it hardly showed.
* **Ambient occlusion → strong** (the new default; *on (build 134)* and *off* kept): radius 3.5 m, intensity 2.4, power 1.6,
  detail 0.8, and it darkens direct light by 35 % in creases.
* **Crevice shadow baked into every rock built as a solid** (sea stacks, arches, cliff blocks): how much rock lies within
  1, 2.5 and 5 m along each face's normal, up to 70 % darker in cracks, joints and under ledges.
* Cost: at the gorge 53–60 FPS strong against 51–60 on the old setting (1920×1080); the 20 FPS seen in single shots there is
  the first moments while tiles load.
* Return point: build 134 (`1d6a12a`); *Ambient occlusion → on (build 134)*.

## D277 — The rock kit: formations of chunky pieces (2026-11-08)
Tom: "what can we do with procedural generation for rocks so we can have different types of them?", with references
(stylised modular rocks: column clusters, flat slab stacks, stepped piles; the granite tors behind the wargs in a Hobbit
still) and "Yes, build the kit". The common idea: a formation of many distinct pieces with flat faces and softened edges,
not one lumpy blob. `Game/Rewrite/RockKit.cs`, a first pass:
* **A piece**: a box turned and tilted a little, two to four of its corners cut off by planes, bevelled (smooth max), as a
  signed-distance solid; the formation is their union, so the cracks between pieces show (and catch the baked shadow).
* **Four kinds, four variants each** (16 meshes, built once): column clusters (prisms on a jittered grid in an ellipse, the
  tallest toward the middle, tops cut at angles, 11–17 m), slab stacks (3–6 flat layers, each smaller and set off, a slab
  fallen against the side), tiered piles (3–4 rings of blocks stepping up to a middle), tors (big rounded blocks piled two
  or three high, split slabs beside). Rubble round every foot.
* Meshed like the sea stacks (surface nets at 0.55–0.9 m, auto-smooth, the big rocks' material and Tom's textures), the
  crevice shadow lighter and shorter (45 % within 2.5 m: at the stacks' 70 % over 5 m the packed pieces came out black).
* **Placed** in place of the huge boulders on open ground (the same 140 m cells and chances), their kind by the land's rock:
  columns where it is basalt or mountain, slab stacks in sandstone and layered country, tors in granite and mossy country,
  tiered piles mixed in; 0.6–1.4 of their built size. Shadows on; collision a box per piece.
* Setting *Rock formations* (*rock kit* / *boulders (build 134)*). Test flag `--rock-kit`: all 16 in a 4 × 4 grid in front
  of the camera (rows: columns, slabs, tiered, tors).
* Tom: "I like what I'm seeing", but "more of them" and the distribution "needs to be smarter": a pass of their own on a
  55 m lattice, in **outcrops** — patches a few hundred metres across from a world noise, so formations come in groups with
  open ground between — up to ~60 % of the cells there, 2.5 % outside; more on crests (the point against the ground 35 m
  round it), a third in hollows, more by the biome's rock amount and in mountains, a quarter in forest; a group is one kind
  (from the outcrop's own noise, 82 %), bigger in an outcrop's heart and on crests. Seen near Tom's needle spot: 29 near,
  56 middle, 88 far. Frame rate 58–60 with them, 45–60 without, at a taiga test spot.
* **Crisp** (Tom: "crisper faces first"): sampled from the solid, every face came out a little rounded. Now each piece is
  built from its own planes — the box's six faces, a chamfer along each of its twelve edges, the corner cuts — as a true
  polyhedron (its corners every three planes' meeting point inside the rest, each face's corners in order round it),
  flat-shaded, each face its own shade, moss on open tops, the crevice shadow from the pieces' union as before. The pieces
  overlap rather than merge, as kit rocks do. Frame rate unchanged (58–60).
* Open: not yet used for the cliff rocks and sea stacks.

## D278 — Ambient occlusion in sunlight, shadow distance, natural rock kit (2026-11-08)
Tom on build 135: the rock kit "a little bit too simplified. Too regular ... too artificial", "sometimes they feel like they
shouldn't be standing like that", "I still don't see that ambient occlusion" ("in the shadows, it shows up more, while in full
sunlight, it doesn't show at all"), "the shadows end up too close ... I just can't see the setting for it".
* **Why no AO in sunlight**: Godot weighs SSAO's *light affect* (how much it darkens direct light) by the *AO channel affect*,
  0 by default: direct light was never darkened, only the sky's — so it showed in shadow and vanished in sun, as Tom saw.
  Strong AO now sets the channel affect to 1, light affect 0.45, intensity 4.5, power 2.8, radius 2.6 m, detail 1.4. At a
  rock in full sun: its foot 35 % darker, open ground 10 %. Also Tom's saved `fx.ssao=1` was build 134's weak one (D276 put
  strong at 2): options reordered (off / strong / on (build 134)) so his saved choice gets strong. Test flag `--debug-ssao`
  shows the AO buffer.
* **Shadow distance** (*Lighting and effects*, new): by quality (90 / 200 / 450 m, as before) or 700 m, 1.2 km (default),
  2 km; with a far reach the first three splits stay small (4 %, 12 %, 35 %) so near shadows stay sharp, splits blended.
  In a dense forest 40–46 FPS at every distance (distant tree cards cast none).
* **Rock kit less regular**: each piece's six faces turned each its own way (sides leaning in toward the top, tops sloping),
  2–4 extra corner cuts, deeper; chamfers along the edges between those general faces.
* **Stable**: a tor's upper blocks rest centred on a lower one, smaller and sunk into it (before: anywhere at any height,
  overhanging); slab stacks keep each layer's middle over the one below; formations not on slopes over ~35°, leaning a third
  with the ground and sunk deeper on a slope.
* Return point: build 135 (`8e5a174`).

## D279 — Trees cast shadows as far as the shadows reach (2026-11-08)
Tom's dumps 153107 (700 m) and 153117 (2 km): "almost no difference", "I don't think 2 km is actually 2 km". The shadow map
did reach 2 km, but nothing out there cast into it: only the near ring of trees (110 m, the detailed model and its lighter
shadow twin) cast shadows; the lighter model beyond and the distant tree cards had shadows off.
* The lighter tree model (to the detailed-tree range, ~400 m) casts shadows from *Shadow distance → 700 m* on; the distant
  tree cards (impostors, to ~1.6 km) at *2 km* (in the shadow pass the card faces the sun, so its shadow is the tree's
  silhouette from there). The setting now rebuilds the tree cells when changed.
* At Tom's spot (1920×1080): by quality 58 FPS, 700 m 54, 1.2 km 47–49, 2 km 46 then dipping to 36 (the cards' shadows cost);
  the dark share of the middle distance from 19 % to 24 %.
* The default stays 1.2 km (no card shadows); 2 km is the full look for strong machines.
* Tom: "some trees not cast shadows, and shadows have different directions": in the shadow pass each card turned to the
  shadow camera's position, which moves from split to split — they faced all ways, some edge-on. Now in the sun's
  (orthographic) shadow pass every card faces the sun itself (`TreeImpostor.gdshader`): all shadows one way. (Within ~110 m,
  the strong ambient occlusion's dark round foot under each tree can also read as a shadow pointing everywhere.)

## D280 — Plants on cliff rocks where the rock is; the fringe as strands (2026-11-08)
Tom's dump 154929: the overhanging grass "spawn in really weird places, like in midair sometimes ... we need better models".
* **Where**: they were placed on a guessed box (the rock's middle plus fractions of its size), but each cliff rock is a worn,
  tapered, turned block, so its real top and front edge are elsewhere. Now each block shape's top is measured once from its
  own mesh (`RockMeshes.TopHeight`: its upward triangles rasterised over a 40 × 40 grid of its unit footprint — the vertices
  alone left most cells empty and nothing was placed): a bush stands where the top is level, a fringe hangs from the front
  edge (walking out along the top until it drops away), roots come out of the face just under that edge.
* **The model**: one flat sheet of the pixel texture read as a stretched picture. `PlaceholderPlants.Fringe`: nine strands,
  each a narrow slice of the texture with its own length and spread, following the curve over the lip and down, in two layers
  (the back shorter): a tuft. Used for the hanging grass, moss and roots (the terrain lips' dressing too).

## D281 — Oxbow lakes, terrain revision 39 (2026-11-08)
Landform no. 12, first half (Tom: "Start with whatever you feel would be the best"; his order puts the landforms where water
meets land before the water rework). `Game/WorldGen/Oxbows.cs`, placed in the plan after the rivers are final.
* **Where**: beside gentle stretches (under 1.5 m a km) of lowland rivers 10–140 m wide, at least 3 km long, not
  distributaries; on flat land (not mountain, not over 7 m above the water), clear of other rivers, lakes, the sea and each
  other (all 16 points of the crescent and its middle checked). About one per 9 km of such river at Amount 1.
* **Shape**: a crescent (a circle 2.4–4.2 river widths across, 70–420 m, lightly wobbled) 60–160 m from the river, its
  open side toward it, the horns tapering to nothing; a shallow bed 1.5–3.2 m deep. Still water a little above the river's
  level (drawn as a pond, as the cirques' tarns: the lake shader for now, the water rework gives it its own look).
* **Closed**: round it the ground is raised to half a metre over the water where it lies lower, so it cannot spill; the
  fens' and wetlands' own pools stay out of the rim (they cut it down).
* **Water wins**: the plan's rivers and lakes are untouched, the crescent only where nothing else is water.
* Test `Landforms: oxbow lakes` (4 worlds, 1375 oxbows): every far side wet at its level, no rim point under the water, no
  river or lake sample changed. *Terrain version → Build 137* = revision 38 (fingerprints frozen in `terrain-build137.json`;
  the fingerprints' sample points miss every oxbow, so revision 39's read the same — the oxbow test is what guards them).
* River terraces (the other half of no. 12) next, then alluvial fans.

## D282 — River terraces, terrain revision 40 (2026-11-08)
Landform no. 12, second half (Tom: "Yes, terraces"). `Game/WorldGen/Terraces.cs`, applied in the river stage
(`TerrainSampler.Terraced`) after the valley profile, to dry ground only.
* **What**: the old floodplains a river left as it cut down. Out from a broad river's bank: the floodplain widened, then one
  to three level treads 15–70 m wide, each 3–7 m over the one below, on risers of about 1 in 2; behind the last a valley
  wall of 1 in 2 up to the ground; all within ~180 m of the bank, fading out by 250 m (the river's reach). Each tread is level
  at a fixed height over the river's bank top, so it follows the river's fall along its length.
* **A cut**: it only lowers the ground (never over 10 m: into a steep hillside the tread follows the hill rather than leaving a
  wall where the river's reach ends). The first model stepped the valley side's own height (flat where the slope was
  squeezed into risers): on these 1-in-4 valley sides that left 8 m treads on near-vertical risers and fewer level benches
  than before. The second stepped only the river profile's ramp, mostly 60–100 m wide: hardly any terraces.
* **Where**: rivers over ~12 m wide (full from 24 m), in patches about 1.7 km across along them (both banks alike: the side
  of the river flips inside tight bends, and a terrace keyed to it jumped 4 m), where the land slopes under about 1 in 10
  (measured 300 m apart: the raster's own gradient jumps at its cell borders), not in gorges, canyons or estuaries, not
  within ~2 lake cells of a lake, and fading out near another river's banks (a tributary's banks cut under its water would
  leave it in a trench).
* **Rivers win**: the channel, banks and every river level are as before (water samples unchanged in the test). The wetland
  pools fade out where there are terraces: their shaping lifted dry ground beside them back over the cut.
* Test `Landforms: river terraces` (4 worlds, 2400 broad valley sides): 869 stepped, more level benches than without (2451
  vs 2136, natural flats included), 87 of 66901 2 m stretches over 42° that were not (the pools' edges), 0 river or lake
  samples changed. *Terrain version → Oxbows (before river terraces; not in a build)* = revision 39 (`terrain-r39.json`).

## D283 — Alluvial fans, terrain revision 41 (2026-11-08)
Landform no. 13 (Tom: "Alluvial fans"), the last of the landforms where water meets land before the water rework.
`Game/WorldGen/Fans.cs`, placed in the plan after the climate (it reads the rain), laid on the ground before the rivers.
* **Where**: the apex is the first point on a stream (3–45 m wide) where it falls over 3 % above and eases to under 0.6 % (and
  under a quarter of that) below, onto land that is not mountain (the plan's mountain share marks only the high ranges:
  rivers start below them, so 7 of 681 rivers ever reached it). Not where the stream leaves a gorge, not over a canyon, a lake
  or the sea, not over another fan. 40 % of such places get one below ~300 mm of rain a year, 6 % above ~1500 (Amount
  scales it): about 40 a world, more than half in dry country.
* **Shape**: an apron 300–800 m long opening 80–120° downstream, 5–12 m of gravel at its head (easing in over the first
  150 m from the stream's mouth) thinning to nothing at its toe, its edge wandering; dry channels radiate over it (up to
  0.8 m deep, ~55 m apart); gravel on it, drawn as the scree look. The first model filled the plain up to a cone built down
  from just above the stream: the plain beside a stream lies above the river's level, so the cone lay under the ground and
  only 13 of 45 fans showed.
* **Rivers win**: they cut through it (a trench near the apex, a fan-head trench); every river and lake sample unchanged.
* Test `Landforms: alluvial fans` (4 worlds, 154 fans, 88 under 600 mm): 144 raise the ground half-way down, none more than
  its gravel's thickness, gravel on three quarters of the fan points, 5 of 36170 4 m slopes over 35° that were under 25°
  (the streams' steep banks it meets steepen a little), 0 river or lake samples changed. *Terrain version → Terraces (before
  alluvial fans; not in a build)* = revision 40 (`terrain-r40.json`).
* Tom, asked whether to make them easier to recognise (a clearer cone with an edge, paler stonier gravel, fewer trees):
  "Leave them subtle". The look stays as built.

## D284 — Water rework: the plan, and the split first (2026-11-08)
Tom: "Start water rework". Plan in `docs/WATER_REWORK_PLAN.md`. Tom's answers: realistic motion matters most ("The water is
important. The realistic motion is important. Shaders are very important."), torn on colour between fully realistic and
simpler, so colour treatments are shown side by side for him to pick, both kept; each new look starts from Experimental 4,
the style he plays; rivers and waterfalls first.
* **Step 1, the split** (no visible change): each tile's water mesh has three parts (sea, river, lake with ponds), each with
  its own material (`WaterMaterials`); all three draw with today's *Water style* until a kind gets its own look. A square
  where kinds meet goes to the part of the highest kind code among its corners (the rule the bank vertices already follow).
  The atmosphere's and wakes' uniforms go to all three; the local water simulation draws with the river's.
* Checked on four views with Experimental 4 (lagoon, waterfall, lake, meander), before and after: the lake identical to the
  pixel; the others differ only as much as two runs of the same code do (the moving sea, floating seeds).

## D285 — Waterfalls: falling water instead of the river's dome (2026-11-08)
Water rework step 2 (Tom: "Yes, waterfalls"; the dome over a fall's lip, his dump 122648, D275). Render only: the terrain
and the rivers are as they were (no terrain revision). `Game/Rewrite/Waterfalls.cs`, `WaterFall.gdshader`; setting
*Waterfalls* (falling water, default / river sheet (build 137)), the tiles rebuilt when it changes.
* **Which**: every stretch of river between two of its points dropping 3 m or more, steeper than 1 in 5, found from the final
  rivers (`FallSet`): the waterfalls module's falls and the glacial troughs' alike (275 in Balanced 7319, from 3 m steps on
  mountain streams to a 172 m drop). The test tool lists them: `--falls=<profile>,<seed>[,x,z]`.
* **The river's sheet** leaves the face out: near a fall, every square whose water lies between the pool's level and the
  lip's (by width it left the sheet's ramp showing beside the falling water: the sheet runs out past the river under its
  banks). The dome sinking just above the lip goes with it.
* **The curtain**: from 4 m above the lip (draped on the river, fading in) down to the pool, as wide as the river (the
  pool's width at the foot) plus up to 4 m a side thinning over the rock: free fall from the lip at the river's speed, or
  sliding down the rock wherever the rock lies higher (first version followed the free fall alone, which reaches the
  pool's level within ~12 m: on a 37 m ramp the curtain ended a third of the way down); fading out as it reaches the pool.
  Streaks and clumps running down at the water's speed, glassy at the lip, white with the drop, churning at the pool, thin
  and broken at its edges, light through it (in a cliff's shade, lit by the sky alone, it was a blue strip). Pulled toward
  the camera a little with distance (coarse terrain across a steep wall stands above the exact ground), drawn after the
  water.
* **At the foot**: white water boiling up and spreading on the pool in patches (a disc a little longer downstream), and mist
  rising (soft particles, more for a higher fall, within 1.5 km).
* Built on worker threads for the falls within 4 km. Looks are a first version for Tom to judge.

## D286 — Foam ran upstream (fixed); river water of its own; stones in rivers (2026-11-08)
Water rework step 3, first part. Tom: "I'm not sure if the river has a flow in the right direction ... where the waterfall is
flowing up the stream", and "rivers also deserve some stones here and there sticking out, so the water flows around it,
makes foam".
* **Foam ran against its drift** (a bug, every experimental style): the foam patterns were read at position + drift × time,
  which moves a pattern against the drift — rivers' foam ran upstream (on a fall's fast face most of all), the open sea's
  foam and its pattern over the simulated foam drifted upwind, the aerated crest streaks too. Now position − drift × time
  (as the ripples always were: their current was right). `WaterSea.gdshaderinc` (styles 2–4) and `WaterExperimental`.
  (Two wind-ripple layers still move as before, one each way in one of them — not foam, left.)
* **River water** (setting *River water*: river water, default / as Water (build 137)): the river part (D284) draws with
  `WaterRiver.gdshader`, experimental 4 with `RIVER2`; on the old-PC renderer the Water style's. So far: foam round rocks
  in slow water too (a broken ring where the water piles against the rock and slides round it, streaks trailing behind,
  clumps drifting downstream: the wakes' foam started only above ~0.6 m/s), laid after the thin-film fade (which took it
  away exactly at a rock's waterline), and lit by the sky like any white surface (the water's sky reflection is drawn at the
  sky's full brightness and drowned the foam in shade).
* **River stones** (setting *River stones*, on by default, tiles rebuilt): in river water under 2.2 m deep, sized to the
  depth so 0.15–0.8 m stands out (up to 4 m across), in patches like riffles, more in mountain streams and shallow water;
  none on a fall's face or a chute steeper than 15 %. Levels 0–1, solid like other rocks; the water draws their bulge,
  wake and foam (`TileBuilder.ObstacleWakes`, styles 2+). About 120 in the area round the test spot, mostly in streams.
* Test tool: `--river-at=<profile>,<seed>,x,z` (the river there: which way it runs, its width and fall).

## D287 — River foam: a ring round stones and banks, turbulence behind; even river speeds (2026-11-08)
Tom on D286's foam: "I need this foam to be more visible. It may be a little bit more cartoony, but with some details";
on a first try (a big cushion round the stone, flecks drifting everywhere): "nothing like that ... Just close around the
objects, like the shore or the stone. Nice ring and behind the ring, when the water flows, some turbulence"; and "Water in
rivers feels sometimes like it has different speeds. I still don't have the feeling of the flow". All under *River water*
(river water / as Water (build 137)), which now rebuilds the tiles.
* **The ring** (`RIVER2`): where the water is only centimetres over what lies behind it, and that is something standing out
  of the bed (a stone, a log: the scene behind is nearer than the bed) or a bottom rising steeply (a bank) — by depth alone
  every shallow riffle was covered in white shards. Crisp, wobbling edge (a little cartoony), a few bubble holes near the
  edge, brighter and dimmer threads inside, a milky halo just outside; wider where the current presses.
* **Turbulence behind a stone**: broken, churned foam trailing downstream from its sides and middle, drifting with the
  current, out to ~6 radii, only where the water moves.
* **The bank's edge**: a river's sheet now fades over its last square at the banks (as the sea's does) instead of ending
  in the triangles' sawtooth where the bank lies a little under the water — the ring drew that sawtooth in white.
* **Even speeds**: a river's current from its fall over ~120 m along it (√fall × 5 + 0.45 m/s, up to 3.5), faster in the
  deep middle, slower toward the banks, its direction leaning on the river's course — the surface's slope between two
  vertices a metre apart jumped from place to place. Faster water's ripples are rougher, so it glints more in sun.
* **Ripples** slide 2.8 s before each copy fades into the next (was 1.4 s: a pulse, not a flow).
* Dropped after Tom saw them: the big foam cushion and the flecks drifting over all river water.

## D288 — Stones along steep river banks; calmer river ripples (2026-11-08)
Tom: "Keep tuning first", then "Maybe the issue is jagged shore. It's very sharp in the area where you're testing this."
* **The jagged shore**: where a bank rises steeply out of a river, the flat water meets a wall of 1 m grid triangles and the
  waterline zigzags along their edges; D287's foam ring drew every tooth in white. As with the cliffs (D272), stones cover
  it: along steep river banks (ground within −0.6…+1.2 m of the nearest river water within three grid steps, slope over
  ~25°) a stone every few metres straddles the waterline, 0.9–2.5 m across, half in the water (*River stones*). The ring
  along banks is fainter than round stones.
* **Ripples**: with D287's even, faster currents the ripples glinted like broken glass: 30 % lower in river water.
* **Turbulence behind stones** fades with the wake's weight squared: where it fades (between two rocks, a wake's ends)
  the frame blended across triangles drew straight-edged white shapes.
* **Fewer stones in calm lowland rivers** (half the shallow-water share; mountain streams as before).
* Animated captures (24 frames, 0.1 s) of a gorge stream and a lowland river for Tom, `--extra-yaws=0,…,0 --extra-every=0.1`.

## D289 — River foam lacier and moving; river caustics carried by the current (2026-11-08)
Tom, on D288's clips: the foam "a little bit too solid. Too uniform and still a little bit static behind the rocks and
around them", and the caustics "I believe they are doing something wrong". River water only (`RIVER2`).
* **Foam**: no longer a solid white band. A lace of bubble threads at two sizes and broken clumps, carried by the current
  (two copies sliding 2.4 s and cross-faded, as the ripples), solid only in broken patches right against a stone, partly
  see-through where thin (55–95 % opacity), its edge wobbling with the moving water, a fainter milky halo outside.
* **Caustics**: the net of light on a river's bed shimmered in place with cells over a metre wide; now finer (cells about
  half the size) and carried downstream by the current (two copies over 3 s, cross-faded, the half-faded pair brightened
  back), fading in a little deeper (3–15 cm) and with depth.
* Clips again for Tom (lowland river from closer, gorge stream).

## D290 — River foam from the rocks' real place; waterfalls as wide as their stream (2026-11-08)
Tom's dumps 213930–214703 (build 138): "blocky foam. It still doesn't look right. Weird waterfalls the water flow seems
to be okay now"; and "we need to fix the rivers first" (before the other water kinds).
* **Blocky foam round stones**: each rock's frame (downstream, across) was baked on the water mesh's vertices a metre apart
  and blended across its triangles, so the foam behind a stone ended in straight triangle edges (214353, a wide straight-
  edged field), and the ring came from the contact with the rock's low-poly outline (angular, 213930). Now the rocks
  standing in river water (`TileData.RiverRocks`: world x, z, waterline radius; level 0–1 tiles) are handed to the river
  water each frame, the 32 nearest within 150 m (`WorldStreamer.NearRiverRocks`, uniform `river_rocks`), and the river
  shader works per pixel from each rock's real place: a round ring at its waterline, wider upstream where the water piles
  against it, its edge wobbling; the bulge and wake ripples; turbulence behind it out to ~2–6 radii. The contact ring stays
  only along banks, fainter. The lace inside thinner (it read as cracked glass).
* **Waterfalls** (214522/214703: a 5 m stream got a ~20 m sheet curled round the gorge's wall, a V-shaped notch cut in the
  water above): the curtain is as wide as the river at the lip (+1 m, a quarter wider toward the foot), one height across
  each row (the centre line's: falling free or sliding on the rock), not each column following the rock beside it; the
  river's sheet is cut only 3 m past the river's sides and from 4 m above the lip. The curtain's falling strands stronger,
  white against glassier gaps, its edges fraying with the strands.
* Dump 214029's dark streaks were the local rain (H), not the river.

## D291 — Falling water: no upward crawl, no cut-off lines, a glassy lip (2026-11-08)
Tom, watching the wide fall's captures: "One part of the water flow flows up, and the sides are too regular. There's a clear
cutoff."
* **Flowing up**: the curtain's strands were drawn at (metres down − speed × clock); the water speeds up as it falls, so
  the pattern sheared more the longer the game ran and crawled upward where it accelerated (the bug rivers' ripples had,
  D59). Now each vertex carries its travel time from the top (UV2.x, seconds), the strands are drawn at (travel time −
  clock): everywhere at the water's own speed, stretching as it accelerates, never shearing.
* **The foam at the foot** spread out in rings every way, also back up toward the fall; now it churns and is carried off
  downstream (its UV is the fall's frame: downstream, across).
* **Cut-offs**: the river's sheet was cut from 4 m above the lip and the curtain began 2 m above it (a line across the
  river with neither); now the cut starts 1.5 m above and the curtain 3 m above, fading in. At the sides the sheet is cut
  3 m past the river and the curtain stopped short; now it reaches 3.5 m past the river's sides, fading out over them, its
  edges fraying with the strands.
* **A glassy lip**: white once the water falls at 6–13 m/s (a metre or few below the lip) or slides on rock; from ~5 m/s it
  was white at the lip.
* Tom's reference for later (`uncharted.gif`, Uncharted 4): billowing, sunlit clouds of spray and mist over falling water
  and rapids, for waterfalls and rivers both — "Not now, but maybe".

## D292 — Billowing spray and mist; the wide fall's sides on the terrain (2026-11-08)
Tom: "Yes, spray and mist" (after his Uncharted 4 reference, `uncharted.gif`: billowing sunlit spray over falls and rapids),
"Let me guess, the wide waterfall is a flat plane with a texture ... It goes through the terrain", and a screenshot with
the curtain's sides marked in red.
* **Spray** (setting *Spray and mist*: billowing spray, default / simple mist (build 138)): `Spray.gdshader`, particles drawn
  as soft billowing puffs (a lumpy edge rolling as they age), lit as balls of droplets (toward the sun bright, beneath in
  shade, light through them, never grey: they scatter the sky's light), fading where they meet water or rock; drawn after
  the water and the falling water. `Spray.cs`: at each fall's foot clouds rolling up and drifting downstream, sized by its
  height and width; off the face of falls over 8 m, finer spray; on rivers (*River water*), small puffs on the upstream face
  of stones where the current runs over ~0.9 m/s (a pool of 16 emitters on the nearest stones). At the wide fall the frame
  rate with spray 52, without 50–51 (no measurable cost there).
* **The curtain** (Tom's question): a mesh sheet following the water's path, not a flat plane; it lies 0.3 m over the
  rock. D290's single height per row made a 74 m fall over a curved slope cut into it; now each column falls free or slides
  on the rock under it, held to within a metre of the centre's path outside the river's own width, fading where the rock
  beside rises into a wall. Columns that end on the dry bank above the pool (the sides of a wide fall over a V-shaped gorge:
  each column has the centre's rows) fade out over the lower half of their way down instead of ending in a hard line along
  the bank (Tom's red lines). The river's sheet is cut past the fall's sides by 3 m or a quarter of the river's width (wide
  falls' sheets spread further under their banks), and the curtain reaches half a metre beyond that.

## D293 — Rapids that look like rapids (2026-11-08)
Tom: "Keep fixing rivers". A survey of six river spots in Balanced 7319 (two rapids, a confluence, a 96 m wide river, a
sea mouth, a lake mouth; test tool `--river-spots=<profile>,<seed>`) showed streams falling 7 % looking like calm,
glass-clear pools with stones in them.
* **Speed**: a river's current is √(fall per metre) × 8 + 0.45 m/s (was × 5, D287), up to 3.5, faster in the deep middle:
  a 7 % stream ~2.5 m/s (was 1–1.8), a 3 % one ~1.8, a 0.1 % lowland river ~0.7.
* **Churned water** (`RIVER2`): from ~1.1 m/s the water turns milky (air through it hides the bed), in patches drifting
  with the current, up to 85 % at 2.4 m/s; white water from 1.2 m/s, full at 2.6 (was 1.0–2.8, reached too late).
* Not changed: the reddish band along river banks (the bank's ground look) and the river's flat surface (no wave motion
  in the mesh yet; Tom: "Not yet").

## D294 — Tom's water textures prepared (2026-11-08)
Tom: "I added a new zip file with textures that we might use. I'm not sure if they will be seamless and tileable".
`River_Foam_and_Waterfall_Mist_Textures.zip`, unpacked as given in `ArtKit/WaterTextures/` (six 1254 px RGBA PNGs).
* **River foam** (broken patches, fine bubble lace, flowing streaks): white with transparency over a faint dark veil, and
  not seamless (a brightness step across the joins, strands cut off at the edge). `tools/seamless_foam.py` makes them one
  channel (brightness × alpha, the veil dropped), levels the step across each edge with a smooth correction (structure
  kept), then cross-fades a narrow 40 px band: `Assets/Water/river_foam_*_tiled.png`, 1024 px, no visible joins (a wide
  150 px cross-fade, the first try, ghosted).
* **Mist and spray** (rising plume, soft cloud, fine droplets): single puffs with transparent edges, used as particle
  sprites as they are: `Assets/Water/waterfall_*_sprite.png`, 512 px.
* Not used in the game yet: how they replace the drawn foam and spray is Tom's call.

## D295 — River foam and spray from Tom's textures (2026-11-08)
Tom: "Yeah, take your approach" (D294's proposal), with a reference sheet of a foam texture pack (a mask channel revealed
by coverage, flow-UV streaks, noise distortion, tiled detail; no textures taken from it, its usage ideas followed).
Imported with mipmaps (`Assets/Water/*.import`).
* **River foam** (setting *River foam*: textures, default / drawn (D293); `RIVER2`): the foam amount reveals a texture
  where its density exceeds what the amount leaves out, so its own holes, threads and bubbles stay (a mask revealed by
  coverage). Carried by the current (`tex_flow`: two copies slid and cross-faded, contrast restored; anchored to the world,
  wrapped every 512 m). Round stones and banks the bubble lace (3 m tile), the ring now graded from solid at the rock to
  lace outward and a little wider; behind stones the broken patches; rapids' white water from the broken patches (6 m),
  turning to the streaks along fast water (`tex_streaks`: 5 m across, 2.5× longer along the flow, in frames on a 16 m
  grid blended between corners so bends do not swing them into arcs), a milky halo where the texture almost shows.
* **Spray** (setting *Spray and mist* gains *billowing spray (textures)*, the default; *(drawn)* = D292): each puff's shape
  and inner detail from Tom's sprites, a little of the drawn churn on top: soft clouds at a fall's foot, a rising plume of
  mist over the pool (new, for falls over 8 m), fine droplets off the falling water and round river stones; lit as before.

## D296 — Tom's build 139 notes: the fall's top, the white water's end, underwater shafts (2026-11-09)
Tom: "This looks good. The river looks really good. Few tweaks needed", dumps 001431, 001445, 001521.
* **The fall's top** (001431): (1) the river's sheet ran on past the river's sides under the banks and hung over the V of
  the wide fall's gorge as a dark ribbed panel — the cut now reaches 2.5 × the margin (at least 15 m) past the river's
  sides, still only between the pool's and the lip's level; (2) whole squares cut away left a staircase along the lip,
  seen through the falling water's top — now the sheet's vertices on the face turn transparent and it fades across the
  last square; (3) columns near the sides held to a metre over the centre's path hung straight down from the lip as a flat,
  stepped wall — now each column keeps its own path and fades where the rock rises well over the water (inside the river
  only past 2.5 m); (4) the fade of columns ending on the dry bank is smoothed with their neighbours' (it drew a staircase
  along the curtain's lower edge).
* **The white water's end** (001445: "shouldn't end so abruptly. Should be more random"): the river's speed took the fall
  of the nearest river point, so it jumped at the halfway line between two points — straight edges across the white water.
  Now blended between the two points along the river; and the speed the white water sees is varied by slow drifting noise
  (±22 %), so where a fast stretch eases it ends in tongues and islands carried downstream.
* **Underwater shafts** (001521: "They come from the side ... it doesn't make any sense"): the shafts come from the bright
  lines of the caustic pattern; each line lights a thin vertical sheet of water, and sheets in a shallow layer seen in
  perspective all meet at one point straight ahead — a fan at eye level, whatever the light's direction. Now (setting
  *Underwater light → full*; *full (build 139)* keeps the old): the lines broken into short bright patches (columns of light),
  the light leaning 60 % toward the vertical (scattered skylight as much as the low sun), reaching ~4 m + 6 × the depth
  instead of 70 m, fainter in shallow water (from 60 %), with an even sunlit glow in the water so it stays as bright.
* Next noted (Tom: "where the waterfall drops on top.. there is no river bed.. the sides.. terrain is smooth there.. water
  would spill"): at a fall's lip the land beside the river lies at the water's level — banks or a rock sill are needed (a
  terrain change: a new revision).

## D297 — Banks at waterfall lips, terrain revision 42 (2026-11-09)
Tom: "where the waterfall drops on top.. there is no river bed.. the sides.. terrain is smooth there.. water would
spill/flow on the sides", then "Yes, do it here". `Game/WorldGen/FallLips.cs`, applied after the river stage to dry ground.
* At every stretch of river dropping 3 m or more steeper than 1 in 5 (the falls the game draws), from ~25 m upstream (0.8 ×
  the width on wide rivers) along the lip and on down the fall's sides (fading toward its foot), the dry ground beside the
  river rises to 1.8–3.2 m over the lip's water — rising from the channel's edge over the bank, fading out 12 m + a quarter
  of the width beyond — as bare rock: a sill the water leaves through in a channel. Only raised, only dry ground: the
  channel, every river level and every lake are as before.
* Test `Landforms: banks at waterfall lips` (4 worlds, 2753 lips): beside each lip, 5 m upstream just past the bank, 5391
  of 5455 dry points a metre or more over the lip's water (3418 before); no river or lake sample changed. *Terrain version
  → Build 139* = revision 41 (`terrain-build139.json`).

## D298 — Falling water as wide as its river (2026-11-09)
Tom, in build 139: "The waterfall is wider than the river." The curtain reached past the river's sides by a margin (up to
a quarter of the width a side: 19 m on the 74 m fall) that hid where the river's sheet was cut. With the sheet now fading out
by itself (D296) and banks at the lip (D297) it is the river's width (+1 m, a tenth wider toward the foot as the water
spreads), fading over its own edges (12 % of the width, 1–4 m).

## D299 — The whole lip pours over, down to the pool (2026-11-09)
Tom (screenshot, the wide fall's sides circled): "Why is there no water in the marked areas? Well, the water is above. It's
just sands there. It doesn't make any sense." The river is 74 m wide to the lip, but the curtain left the gorge's V sides
below it dry: (1) within the river's width a column sliding down a side slope that stayed well over the free-falling middle
was faded out (the rule meant for rock walls beside a river) — now that fade applies only outside the river's width; (2) the
rows ended where the middle reached the pool, part-way down the V's sides — now they go on until the sides have reached the
pool too (up to 2.5 × the fall's length + 20 m), and the river's sheet is cut as far; (3) a dark strip between the curtain
and the pool: the curtain faded out half a metre over the pool and the sheet was cut down to 0.25 m over it — now the curtain
stays solid to the pool's level and the sheet is kept up to 0.8 m over the pool, overlapping it.

## D300 — Rock faces and plunge pools at falls, terrain revision 43 (2026-11-09)
Tom marked the wide fall's lip strip, top corners, a tree in the water, the dark band at its foot, then: "I'm not sure if
this terrain would produce a waterfall like that." The fall was a river level dropping over one stretch (37 m) and the
valley carved as a slope: a V-shaped chute no real fall of 74 m by 42 m has; the curtain fitted to it caused those marks.
Asked how big falls' ground should be shaped, Tom chose "Rock face and wide pool".
* **Terrain** (`FallLips.Pool`, with the lips' banks of D297): from just past the lip (a sheer face over 0.6 m) to the fall's
  foot, across a pool a little wider than the river (0.55 × the width + 3 m a side, its edge wandering), the ground drops to
  the pool's floor — 15 % of the drop deep (2–8 m), a bowl, shoaling over 8 m past the foot into the river below; only
  lowered; bare rock on the face and the walls. The pool fills to the foot's water level (the river's ramp of water over
  the drop becomes the pool), as river water of its reach.
* **Water drawn**: the curtain then falls freely in front of the face to the pool, ending there (on the old ground it slid
  on down the slopes, D299); the river's sheet drops squares spanning from the lip's level to the pool's (a wall of water at
  the face); a river's still water (the pool) takes its river's way and speed, so it churns white instead of lying dark.
* Test `Landforms: rock faces and plunge pools at falls` (4 worlds, 962 falls of 6 m or more): 940 with a drop of over
  half the fall within 4 m of the lip, 949 with the pool's water below it; no river or lake sample away from the falls
  changed. *Terrain version → Fall banks (rev. 42)* keeps the ground before (`terrain-r42.json`; the fingerprints' sample
  points miss every fall, so revision 43's read the same — the test guards it). The banks' test compares revisions 41 and
  42 now (the pools change falls' water).

## D301 — No river water left on a fall's slope, terrain revision 44 (2026-11-09)
Tom, build 140: "Made a few dumps. All show real problems" (112735, 112745 on build 139's ground from the old launcher;
112818, 112829 on revision 43). On revision 43 the river's water sloping down over a fall (its level between the lip's and
the foot's) was left wherever the rectangular pool did not reach: beside the pool's end and at the lip's ends on a bend
(95 thousand sample points around the test worlds' falls). The game cut that water away as part of the falling water, so
stepped dry patches showed beside the pool (112829), and a ledge with sloping water beside the falling water at the lip's
end (112818). Upstream of the lip the river's surface also sagged up to 4 m toward the sides, blended with the drop's.
* **Terrain** (`FallLips`, `Follow`), in the fall's straight frame (from the lip's point toward the foot's; along the
  river's line, water beside the lip on a bend counted as upstream):
  * past the face, all of the slope's water becomes pool — the ground lowered to the pool's depth at its edge, shoaling past
    the foot as the pool does;
  * along the lip's stretch (from 0.8 × the width, at least 25 m, upstream to the face), within the river's width and up to
    4 m more a side, the water eases from the river's own level up to the lip's (level to the edge, no step where the stretch
    begins), and dry ground in that channel below it fills; beyond it the slope's water is dry ground, and the banks of
    D297 rise to full height where that water ends (they rose over the whole inner bank and stayed under the water there);
    the 4 m is a quarter of the width on narrow streams, at least 1 m (4 m doubled an 8 m stream's falling water);
  * a fall's pool keeps its water where a lake above the lip floods its cells (the lowered pool lay below the lake's level:
    lake water there was cut away as the fall's, a dry floor under the falling water — found on a small fall of Mountain
    kingdoms 42 at -11612,68583, on revision 43 too).
* **Falling water**: as wide as the water found at the lip, each side measured (on a bend it reaches further to one side).
* Test `Landforms: no river water left on a fall's slope` (4 worlds, 2753 falls): around each fall, from 10 m above the lip
  to 40 m past the foot and 30 m past the river's sides, river water between the two levels at 198 of ~790 thousand river
  points (revision 43: 40168, counted the same way), no river water under its ground, no river or lake point away from
  the falls changed. *Terrain version → Build 140* keeps revision 43 (`terrain-build140.json`); the current fingerprints
  re-recorded (one sample of Great mainland 42 lies on a lip's stretch).
* Tool: `Tests/WorldGen --map=<profile>,<seed>,x,z,half,step[,revision]` prints ground and water levels on a grid.
* Checked on Tom's fall and on seven falls of other worlds and seeds (Mountain kingdoms 42, Great mainland 7319: small, tall
  and narrow up to 199 m, medium, wide), each beside revision 43 (Tom: "how will other waterfalls that we don't know about
  yet ... behave?"). The revision 43 face test now pins revision 43 (D301 changes the lip's stretch upstream).

## D302 — Tom's build 141 notes: the crash digging by a fall, the sheet behind the lip, the falling water's body (2026-11-09)
Tom: "When I dug close to the waterfall, it crashed the game. The screen went black, and then the game closed", dump 133922,
"From the sides, it looks like a flat sheet ... cover the sides ... at the top, add some of that mist and splashes", and
"slowly start thinking about river currents so they push the player".
* **The crash**: digging starts the local water simulation round the hole, its ground and water read from the terrain. At
  a fall's face a cell's corners hold the lip's and the pool's water (40 m apart); their average lay under the rock, a
  river cell with a negative depth, and the flow divided 0 by 0: NaN spread through the water and onto the player, every
  frame threw (`Atmosphere.UpdateMist`, `Math.Sign(NaN)`) and the screen went black. Now a cell's water is never under its
  floor (`LocalWater.FromSampler`), a river cell with no water over its floor sends none, the flow never divides by zero; and
  the player, if anything ever puts them at a NaN place, is put back at the last good one instead. Test `Water simulation:
  digging beside a waterfall stays finite` (38 holes at the lip, the face, the banks, the pool; 40 s of water).
* **The falling water seen through the river above the lip** (dump 133922: from upstream its back stood out of the river like
  a wall): the river's water writes no depth, so the sheet beyond and below the lip showed through. The curtain now knows the
  lip's level and the water's width there and fades where the river above the lip lies between it and the camera.
* **Body** (setting *Falling water's body → with depth*; *flat sheet (build 141)* keeps the old): a second sheet behind the
  first, back toward the rock by up to a tenth of the river's width (0.6–3 m), growing from the lip, joined to the front along
  both sides — from the side a band of water, not a line; with it spray veils both sides all the way down and fine spray is
  thrown off along the lip.
* **River currents**: a plan in `docs/WATER_REWORK_PLAN.md` (the drawn current pushing a swimming or wading player, a setting,
  over the lip into the pool); not started, Tom to agree first.

## D303 — Tree models: Tom's Light species packs as an option (2026-12-06)
Tom: "We do have some trees that might be useful ... I'm not sure how performant they would be", then "Trees first".
`E:\AntiGrav\JustBadTEXTURES` holds six packs (Polish landscapes, taiga/tundra/islands, tree expansion, vegetation, world
flora, jungle), each standard / Light / Varied; Light: ~1,700 / 560 / 220 triangles over three levels (the woodland pack:
~2,800 / 2,000 / 690).
* **Setting *Tree models***: *woodland pack (build 142)* (default), *species pack* (each slot's tree brought to the woodland
  model's height in that slot), *species pack, real heights* (spruces and firs 24-30 m). Switches live: a new tree
  catalogue, impostors baked anew, a new tree field (`WorldStreamer.ReloadTrees`). Where trees grow, felling, collision and
  everything else stay the slot's own: only the model changes.
* **27 trees** in `Assets/Trees` (17.5 MB), one per slot of `Vegetation.Species` except the dead trees (placeholders kept):
  Scots pine (A/B), Siberian stone pine, Norway spruce, European silver fir, English oak (A/B), sessile oak, silver birch
  (A/B), Eurasian aspen (A/B), Norway maple, Lombardy poplar, white willow, Dahurian larch, European larch B (golden, the
  autumn slot), coconut and Canary Island date palms, Joshua and quiver trees (the cactus slots), umbrella thorn, kapok,
  black alder (wetland), creosote bush, bald cypress (A/B). `species_map.json` maps slot → file, species, height and the
  scale to today's height; `README.md` there.
* Drawn smooth (`CanopySmooth.gdshader`, `TreeBarkSmooth.gdshader`: copies of the woodland shaders with smooth mipmapped
  filtering, the leaves' vertex colours and the pack's alpha cutoff — wind, rain, impostor hand-over and the see-through
  window round the player kept). Textures VRAM-compressed (imported headless they stayed lossless: 1024×512 leaves × 162,
  and the GPU time doubled).
* **Cost** (quick benchmark, Tom's settings, two runs each): forest on foot 24.7 / 29.3 fps → 13.3 / 19.3 (GPU 33-39 ms →
  51-74); flight 29.8 / 30.6 → 36.7 / 38.8. Lighter far away, much heavier inside dense forest — likely leaf overdraw and
  leaf shadows close up (fewer triangles, but large alpha-tested leaf cards). Not the default until that is found.
  (A benchmark profile resets every setting to its default before each scene: `--set` does not survive `--bench-profile=high`;
  compare with `--bench-profile=current`.)

## D304 — Performance: what things cost, mid-distance tree shadows from sun-facing cards (2026-12-13)
Tom: "how you would improve the performance in this game?" Measured first (standard suite's switch-off pass, forest scene,
Tom's settings, woodland trees; frame 32.2 ms, GPU 31.5): all vegetation and objects 12.8 ms; all 3D trees 9.2 (the far ring,
LOD2, alone 6.4); all shadows 8.5 (tree shadows alone 6.4); volumetric clouds 7.6 (cloud quality 3, resolution 2); grass
and plants 2.3; impostors 2.2; every other effect (SSR, water reflections, SSAO, SSIL, fog, shafts, AA) under 1 ms each;
rocks 0.7. The GPU is the limit (game code ~1 ms, CPU render 6 ms).
* **Mid-distance tree shadows** (setting, *Lighting and effects*): since D279 every 3D tree beyond the near ring cast its
  shadow from its lighter model (70 thousand trees, 20 million triangles into the shadow maps on Tom's settings). *Sun-facing
  cards* (default): a shadow-only card per tree, the impostor's picture turned to the sun as the distant impostors' shadows
  are (D279) — 2 triangles a tree; flagged in the instance's custom data so the impostor's hand-over fades do not hide it
  inside the 3D range. *Full models (build 142)* keeps the old; *off*: only near trees cast shadows.
* Measured (quick suite, Tom's settings, two runs each): forest 30.8-31.1 fps → 33.5-33.6 (GPU 31.7 → 29.1 ms); flight
  38.9-39.2 → 41.2-41.5; off: 34.8 / 43.9. The cards take about two thirds of what switching those shadows off would.
* Next by the measurement: the far ring's trees themselves (6.4 ms: batches, hand-over to impostors sooner), the near trees'
  shadows, a cheaper cloud option beside today's (Tom's cloud quality stays selectable), spreading ground collision builds
  (1 % lows).

## D305 — Clouds in the sky at quarter resolution, as an option; what Tom's cloud options cost (2026-12-13)
Tom: "Yes, clouds" (D304: volumetric clouds 7.6 ms in the forest scene). Tom is already on *Cloud quality level → Low*
(D196), and a cheaper march was dropped for its grain (D175), so first what his options cost (forest scene, his settings,
baseline 28.6-29.5 ms GPU): *Cloud shading → smooth* 2.5 ms; fine detail, grain smoothing, mountains shading the clouds:
nothing measurable; the clouds in front of the land ~1 ms (v1, sky only); flat clouds −7.5 ms. So ~6 ms is the sky's volume.
* **Mid-distance 3D trees** (asked first): 3D trees to 400 m instead of 800 m gains only 1.2 ms in the forest (34.0 → 35.5
  fps; flight 41.2 → 44.7) — most of D304's 6.4 ms was their shadows. No change; the knob is *Detailed trees*.
* **Setting *Clouds in the sky*** (`sky.cloud_sky_res`): *half resolution (build 142)* (default: Tom's cloud look stays
  as it is) or *quarter resolution*. Godot's sky has a half- and a quarter-resolution pass; the volume was in the half
  pass and the quarter pass carried the fog's measured transmittance (FOG_UNDO_K) — by the setting the two swap
  (`Sky.gdshader`, uniform `cloud_sky_quarter` in `SkyCommon.gdshaderinc`). Clouds in front of the land (CloudsNear) unchanged.
* Measured (quick suite, Tom's settings, A-B-A-B): forest 33.4-33.8 fps → 37.8-37.9 (GPU 29.1 → 25.8 ms); flight
  40.8-41.9 → 45.4-45.5. Look (paired capture, broken cumulus at 11:00): the same shapes, wisps a little softer, no blocks.

## D306 — Near-tree shadows from cards beyond 90 m: tried, dropped; Godot 4.8 noted (2026-12-13)
Tom: "The worst issue ... is that when I'm on the ground in a dense forest, I get around 30 FPS." Draft (never committed; a
setting *Near tree shadows → models close by, cards beyond*): a near cell's shadow twin (the lighter model, shadow only) to
90 m instead of the full-detail range + band (160 m on Tom's settings), the sun-facing cards of D304 beyond.
* Look: on foot at 08:30 and from 35 m up, no visible difference.
* Measured (forest scene, Tom's settings, A-B-A-B): 34.4 / 33.9 fps without, 33.9 / 33.7 with — nothing. The near trees'
  shadow cost is in the cells right round the player (their trees fill the shadow maps), not in the 90-160 m band.
  **Dropped**: no gain, so no setting.
* Where the forest scene stands on Tom's settings (woodland trees): 31 fps before D304, 34 with the far trees' shadow cards,
  38.1 with *Clouds in the sky → quarter resolution* too (GPU 25.8 ms). Tom's saved *Tree models* is the species pack
  (13-19 fps on foot in dense forest, D303): the first thing to check when he sees ~30 fps or less.
* **Godot 4.8** (released 2026-12-10; Tom has the .NET build in `F:\Godot4.8`): experimental mip-level texture streaming (VRAM,
  not frame time), screen-space contact shadows for directional lights in Forward+, multi-bounce AO, much faster removal of
  many nodes (may help streaming hitches), C# on .NET 10 (SDK 10.0.405 is installed; the project targets net8.0 and
  Godot.NET.Sdk 4.7.2). Not tried. An upgrade is its own task: on a copy, benchmark before/after, 4.7.2 kept as the return point.

## D307 — Godot 4.8 and .NET 10 (2026-12-26)
Tom: "I think it's time to move the project to Godot 4.8." From Godot 4.7.2 / net8.0 to 4.8 / net10.0 (4.8's GodotSharp is
net10.0 only), as a step of its own, before the vegetation migration, so its effect can be told apart. **Return point: `bf48548`**
(4.7.2; `.tools/godot/Godot_v4.7.2...` still runs it).
* No game code changed: nothing the game uses broke between 4.7 and 4.8. Project files, launchers (they look in
  `.tools/godot/Godot_v4.8-stable_mono_win64`, then `F:/Godot4.8`), export presets and tools point at 4.8. The export
  templates' folder now carries the version (`.tools/templates-4.8`): the old unversioned one would have packed a 4.8
  project with 4.7.2 templates without a word. The 4.8 templates are not installed yet: needed before the next Preview build.
* **Worlds unchanged**: all 124 headless tests pass on .NET 10 (4,521,420 checks), every frozen terrain fingerprint among them.
* New suite *vegetation* in `Content/benchmarks.json` (forest, running through a forest, lake, flight; tree models A-B-A-B).
  Tom's settings, 1080p, RTX 3080, woodland trees, mean of two runs, 4.7.2 → 4.8: forest 33.1 → 33.2 fps; forest-run 39.4 →
  40.2; lake 32.2 → 33.2; flight 38.5 → 39.6. No shader errors; the same 15 compiler warnings.

## D308 — The plant library: Salt & Timber's trees and how it draws them (2026-12-26)
Tom: modernize trees, vegetation, LOD, rendering and physical interactions with Salt & Timber as the reference; leave water,
terrain deformation and digging alone; performance first. The comparison, point by point: `docs/VEGETATION_MIGRATION.md`.
*Tree models → plant library* (setting; the default stays the woodland pack until Tom decides). **Return point: `8c51a00`**, or the setting.
* 28 trees exported by BadVeggies (`Assets/Plants`, files only; recipes of the added ones in `recipes/`), one mesh, material
  and draw per level. The code is written anew (`PlantLibrary`, `PlantField`, `PlantPieces`, `TreePlant*.gdshader`).
* 64 m cells drawn through the RenderingServer without nodes; each tree picks its own level in the vertex shader (a whole
  128 m cell used to be detailed when it touched the ring). Near shadows by the lightest model, farther ones by D304's cards.
  Impostors kept (theirs cost more triangles), baked from the new models.
* Felling: one instance zeroed, not a cell rebuilt; the notch in the wood, the crown bending on the ground, the tree's own logs.
  The host's rules, saves and multiplayer messages are the same.
* No two trees quite the same shade, by the tree's turn, so its impostor has the same one.
* Branches reach the ground, so the camera can stand inside a crown and see only black: leaves within 1-3 m of it dissolve
  (their shadow stays).
* Measured (suite *vegetation*, Tom's settings, 1080p, RTX 3080, woodland → library, mean of two each): forest 33.5 → 39.2 fps
  (GPU 29.0 → 24.7 ms, triangles 22.0 → 12.6 M, draws 5349 → 6999), running through it 40.3 → 44.4, lake 33.4 → 37.4,
  low flight 39.9 → 47.2 (frames over 33 ms: 37 → 17). Video memory the same within the noise, main memory 0-60 MB less. Draw
  calls go up in forest and at the lake (smaller cells); CPU rendering up 0.4 ms there: the GPU is the limit. The worst
  streaming frames in flight are ground collision, as before.
* Checked: `--gameplay-test` (all of the felling), `--save-test`, `--collision-test`. The gameplay test's campfire steps fail for a
  reason of their own: it still asks to make a campfire, which has been placed as a building piece since D121.
* Not done: Salt & Timber's forest layout (kinds together, light-loving ones at the edges): for new worlds only, as an option.

## D309 — Salt & Timber's look as settings: ground, stone, grass, tones (2026-12-26)
Tom would not mind changing the art style to Salt & Timber's, "the same textures". All settings, defaults unchanged:
* *Ground textures → Salt & Timber*: its grass, forest floor, rock and gravel on Thornwake's ground, in the biomes' colours, and its
  stone on the rocks. The sandstone's broad white bands are kept at a quarter (over a boulder they read as smears).
* *Grass and plants → Salt & Timber*: its small plants as meshes. All tufts to the full grass distance cost 5 ms in a forest;
  half of them (they are twice as wide as the sprites) to 40 % of the distance cost nothing measurable; the ground's own
  grass carries on beyond.
* *Look → Salt & Timber*: AgX tones (white 8, contrast 1.45, exposure ×1.5, saturation 1.14). Free.
* Measured (suite *salttimber*, each part on top of the library trees): forest 38.2-39.4 fps, flight 46.4-47.5, all within the noise;
  the grass has more frames over 33 ms in flight (39 against 17).
* Seen in temperate forest, plains, desert, bayou, taiga, coast and lake.

## D310 — Salt & Timber's atmosphere as a setting (2026-12-26)
Tom: "Let's try salt and timber atmosphere clouds included." New setting *Sky → Atmosphere* (`sky.atmosphere`): Thornwake (default,
untouched) or Salt & Timber; switches live. **Return point: `7251847`**.
* Written anew after that game: `SaltAtmosphere.cs` (the sun's light through the air, light on clouds, cloud map, billow volume),
  `SaltClouds.gdshaderinc` (the air's colour and the cloud march), `SkySaltTimber.gdshader` (sky), `SaltCloudsNear.gdshader` (the
  same clouds in front of land and below you; Salt & Timber itself has them only behind).
* Its exposure of the hour (dark noon, open night) is multiplied into the light instead of the tone mapping, so torches, fire, water
  and every other amount of light in Thornwake keep their values. Plain AgX tones; Look's tones and the colour grading are off.
* Kept from Thornwake: moon, stars, aurora, meteors, rainbows, storm deck, fronts, lightning, mist, light rays, weather's cloud cover.
  Dropped under it: cirrus, halo, far cloud types, the cloud sea, cloud renderer settings.
* One cloud map for everything: cloud shadows, beams, air rays, the sun behind a cloud and the water's reflections use the new map
  (14 km period) and its curve. The air rays draw little haze over the open sky, whose air is already in it (they greyed the noon
  blue), and their haze thins with the camera's height (land seen from above went white).
* Measured (new suite *atmosphere-style*, Tom's settings, 1080p, RTX 3080, mean of two each, Thornwake → Salt & Timber): forest 42 → 58 fps,
  lake 39 → 57, flight 50 → 64, looking up at broken cloud 50 → 106, valley and peaks 55 → 70. Partly because the same cover
  setting puts less cloud in its sky.
* Known: a faint step in tone at the horizon across clouds seen from inside the deck; nights are as black on the ground as
  Thornwake's.

## D311 — Freezes and uneven steps while moving removed
Tom: water and clouds move strangely. Measured in flight over his mountain world: a freeze of about 100 ms roughly every 0.6 s
(27 in 17 s), and frames with no movement followed by a double step.
* The local water simulation sampled the ground of its new chunks on the main thread each time the player crossed two chunks. It is
  now sampled on worker threads and handed over when ready (`LocalWaterView.FollowPlayer`). If the ground was dug meanwhile, it is
  sampled again on the main thread, as before.
* The player's body and the camera are drawn between the last two physics steps (`WorldLab.DrawnOffset`), 1/60 s behind.
* Result, same flight: 54 -> 60 fps, no long frames while moving, no frames without movement.

This is not the back-and-forth sliding Tom described: that was not reproduced in recordings. The sea's ripple layers do run in
opposite directions (some upwind), so the surface sloshes in place; the new water must send every layer downwind.

## D312 — Everything you see rebuilt from scratch, after Salt & Timber (2026-12-27)
Tom: strip everything except the terrain generation; take Salt & Timber's light, clouds, atmosphere and water; no ground fog; remove
all settings, effects and versions, water shaders included. **Return point: `53e83ac`** (all earlier looks and settings).
His words also cover taking Salt & Timber's shaders over, against the rule "other repositories are ideas only"; it is his project.
* **Kept**: world generation, digging, the local water simulation, weather simulation, gameplay, multiplayer, saves. No world changes.
* **One of each**: one sky with its clouds (`Sky.gdshader`), one light (`SkyLight.cs`, `Light.gdshaderinc`), one water
  (`Water.gdshaderinc`: sea and fresh), one ground, one set of trees and plants. Settings: from more than 130 to 43; what is
  left is quality, distances, time, weather strength, sound, controls. No looks, presets or styles.
* **Gone**: ground fog and mist, light beams and air rays, sun shafts, lens drops, wet clothes, wakes and spray, heat shimmer, birds and
  insects, dust devils, colour grading, volumetric cloud passes, tree shadow stand-ins. Clouds are part of the sky now: they do
  not pass in front of peaks or lie below you.
* **Things no longer sway back and forth.** Found in the code: plants swung by `sin(TIME * wind)`, so after an hour every gust threw the
  swing far forward and back, and the sea's ripple layers ran against each other. Now gusts, ripples and clouds add up the way they
  have come and only move downwind (`gust_travel`, `ripple_near`, `cloud_offset`). Filmed: clouds and sea move one way, evenly.
  Patterns are fixed to the world, so nothing shifts when the scene's origin moves.
* **Air**: the fog is about a quarter of Salt & Timber's, whose views reach 2-3 km and ours 10 and more; at its strength mountains 4 km
  away were white. Under trees and under a closed sky the exposure opens by up to 90 % and 110 %.
* **Beach**: the generator keeps dry land by the sea at least 17 cm above it, and the surf drew that ledge as a white staircase. The
  drawn ground is evened out there by a few centimetres (`TileBuilder.ShoreHeight`); the land itself is unchanged.
* **Measured** (suite `rebuild`, Tom's settings, 1080p, RTX 3080, two runs; Thornwake's look -> D310 -> now, fps):
  forest 42 -> 58 -> 76, lake 39 -> 57 -> 93, flight 50 -> 64 -> 88, broken cloud 50 -> 106 -> 227, valley and peaks 55 -> 70 -> 106.
  Flight still stutters: its slowest 1 % of frames run at about 25 fps while terrain streams in.
* Known: at Tom's night darkness (3) nights are close to black away from a torch; volcanoes and snowfall were not looked at after
  the rebuild.
* `--find-sites` also prints views of waterfalls, volcanoes and landmarks; `--hide-hud` for captures.

## Planned — Biomes, later phases
Overlays (coast, riverbank, floodplain, cliffs), local terrain features (dunes, needle spires, ravines, boulder
fields), large features before erosion (volcanoes, mesas/canyons, glacial valleys), atmosphere, gameplay hooks,
World Site Editor pages: see `docs/BIOMES_PLAN.md`.
