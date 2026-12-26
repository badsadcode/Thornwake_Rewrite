# Vegetation migration: Salt & Timber's architecture in Thornwake

Tom's brief (2026-12-26): modernize the trees, vegetation, distribution, LOD, rendering performance and physical
interactions with Salt & Timber (the BadVeggies demo world) as the technological reference; keep water, terrain
deformation and digging, the visual identity and the gameplay; replace a legacy system where the newer one is clearly
better. Code is written anew here (CLAUDE.md: other repositories are sources of ideas); the trees come over as exported
files, the studio's way of connecting projects.

## What was compared

| | Thornwake up to build 142 | Salt & Timber | What Thornwake takes |
|---|---|---|---|
| Tree models | woodland pack (17 kinds, pixel textures), 12 code-built placeholders; species pack as an option | BadVeggies exports: one mesh, one material and one draw per level; crowns of single-sided cards made for little overdraw | **BadVeggies trees for all 29 slots**, placeholders and dead trees included (`Assets/Plants`) |
| Unit of drawing | 128 m cells, a node per species × mesh part × level | 64 m cells, a multimesh per species × level through the RenderingServer, no nodes | **the latter** (`PlantField.cs`) |
| Level of detail | by cell: every tree of a cell touching the 140 m ring is drawn detailed | tree by tree in the vertex shader; the file says where each level ends (≈ 45 / 110 m at Thornwake's sizes) | **the latter** (`TreePlant.gdshader`) |
| Near shadows | the lighter model, by cell | the lightest model, tree by tree | **the latter** |
| Farther shadows | a card facing the sun per tree, 2 triangles (D304) | the crossed-pictures billboard, 10 triangles | **Thornwake's stays**, now starting tree by tree |
| Distant trees | pictures from 8 sides and above on a card facing the camera, 2 triangles; swaying, blended | crossed pictures, 10 triangles | **Thornwake's stays** (baked from the new models) |
| Lighting | Godot's, with translucency and the sun's glow shared by leaves, grass and impostors | its own `light()` | **Thornwake's stays**: the trees must match everything round them |
| Felling, drawn | the whole 128 m cell is built again; box for a notch; the crown vanishes; a plain cylinder is the trunk | the instance is zeroed; the notch painted into the wood; the crown bends and is pressed on the ground; the tree's own logs | **the latter**, driven by Thornwake's host rules, saves and multiplayer as they were |
| Where trees grow | a jittered lattice, the biome's species mixed tree by tree | kinds stand together, light-loving ones at the edges, wide crowns get room | **not done yet**: an option for new worlds (existing worlds must not change) |
| Water, terrain, digging | | | untouched |

The engine moved to Godot 4.8 first, as its own step (D307), measured on its own.

## Result

Woodland trees → plant library, both on Godot 4.8, Tom's settings, 1080p, RTX 3080, mean of two runs each (suite
*vegetation*):

| Scene | fps | GPU ms | triangles | draw calls | frames over 33 ms |
|---|---|---|---|---|---|
| Dense forest, standing | 33.5 → **39.2** | 29.0 → 24.7 | 22.0 → 12.6 M | 5349 → 6999 | 6 → 2 |
| Running through the forest | 40.3 → **44.4** | 24.0 → 21.7 | 11.7 → 5.7 M | 3232 → 3125 | 2 → 2 |
| Lake, long view | 33.4 → **37.4** | 29.2 → 26.0 | 11.4 → 6.3 M | 3452 → 4843 | 23 → 1 |
| Low flight (streaming) | 39.9 → **47.2** | 24.1 → 20.0 | 16.0 → 5.8 M | 3642 → 4035 | 37 → 17 |

Memory is about the same. The worst single streaming frames in flight come from ground collision, before and after. Decisions: D307 (engine), D308 (trees),
D309 (Salt & Timber's ground, stone, grass and tones as settings).
