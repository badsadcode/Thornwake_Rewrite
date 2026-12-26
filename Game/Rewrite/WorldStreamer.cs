using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Thornwake.World;
using Thornwake.WorldGen;

namespace Thornwake.Rewrite;

/// <summary>
/// Streams the terrain as nested LOD rings (a quadtree "clipmap" in tiles): level 0 is 64 m tiles at 1 m spacing
/// around the player; each coarser level doubles tile size and covers the ring outside the finer one, out to
/// level 7 (8 km tiles, ~20 km radius). Tiles are built on worker threads from the deterministic sampler and
/// committed on the main thread within a time budget. Positions are float offsets from a double-precision origin
/// that is rebased as the player travels, so precision never degrades far from the world centre.
/// </summary>
public partial class WorldStreamer : Node3D
{
    public const int TopRadius = 2;
    /// <summary>LOD levels (7 → ~10 km, 8 → ~20 km, 9 → ~40 km view distance); from the terrain distance setting.</summary>
    public int Levels { get; private set; } = 8;
    public int Resident => _tiles.Count;
    public int Pending => _jobs.Count;
    public int Missing { get; private set; }
    public int Built { get; private set; }
    public double LastBuildMs { get; private set; }
    public double LastCommitMs { get; private set; }
    public double MaxCommitMs { get; private set; }
    /// <summary>Main-thread time spent committing finished tiles in the last <see cref="Update"/> (benchmark).</summary>
    public double FrameCommitMs { get; private set; }
    /// <summary>Last Update's commit time split up (benchmark): terrain and water meshes, collision shapes, objects
    /// (trees, grass, rocks, cards), adding the tiles to the scene (physics bodies register here), the tree field.</summary>
    public double CommitMeshMs { get; private set; }
    public double CommitCollisionMs { get; private set; }
    public double CommitObjectsMs { get; private set; }
    public double CommitEnterMs { get; private set; }
    public double CommitFieldMs => _field.FrameCommitMs;
    /// <summary>Of <see cref="CommitCollisionMs"/>: the ground's triangle shapes (the rest: trees, rocks, logs, bushes).</summary>
    public double CommitGroundMs { get; private set; }
    private readonly Dictionary<TileKey, PendingCollisionTile> _pendingCollision = new();

    /// <summary>A level-0 tile whose collision is being built, a piece per step.</summary>
    private sealed class PendingCollisionTile(Node3D root, TileData data)
    {
        public readonly Node3D Root = root;
        public readonly TileData Data = data;
        public StaticBody3D? Body;
        public int Next; // next ground piece
        public bool GroundDone; // the body (ground) is in the scene; trunks, rocks, logs and bushes follow in batches
        public IEnumerator<CollisionShape3D>? Objects;
    }

    // Object shapes added per step, the budget checked between steps (a dense forest tile has ~1,000; all at once took up
    // to 15 ms; batches of 128 still up to 16.6 ms on Tom's PC: rock hulls are slow to build).
    private const int ObjectBatch = 16;

    // The ground's triangle shape is built in pieces of this many triangles (a whole 64 m tile, 8,192 triangles, took
    // ~18 ms in one go: a hitch whenever a tile arrived).
    private const int GroundPieceTriangles = 1024;

    private void DropCollision(TileKey key)
    {
        if (!_pendingCollision.Remove(key, out var p)) return;
        p.Objects?.Dispose();
        if (!p.GroundDone) p.Body?.Free(); // a half-built body is not in the scene yet (otherwise it goes with its tile)
    }
    public int PendingCollision => _pendingCollision.Count;
    public long Triangles { get; private set; }
    /// <summary>Instances committed so far (diagnostics): grass tufts, rocks, props, far tree cards.</summary>
    public long GrassCommitted { get; private set; }
    public long RocksCommitted { get; private set; }
    public long PropsCommitted { get; private set; }
    public long FarTreesCommitted { get; private set; }
    /// <summary>Everything visible is in place (collision may still be building: see <see cref="PendingCollision"/>).</summary>
    public bool Settled => _sampler != null && Missing == 0 && _jobs.Count == 0 && (!TreeField.Enabled || (Impostors.Ready && _field.Settled));
    public TreeImpostors Impostors { get; private set; } = new();
    private TreeField _field = null!;
    public TreeField Field => _field;
    public void ResetCommitStats() => MaxCommitMs = 0;

    private TerrainSampler? _sampler;
    private long _revision;
    private double _originX, _originZ;
    private readonly Dictionary<TileKey, Node3D> _tiles = new();
    // Rocks standing in rivers on the level-0/1 tiles drawn now (D290): world x, z, radius.
    private readonly Dictionary<TileKey, List<Vector3>> _riverRocks = new();

    /// <summary>The rocks standing in rivers nearest a world point (up to <paramref name="into"/>'s length, within
    /// <paramref name="range"/> metres), in scene coordinates (x, z, radius, 0); returns how many.</summary>
    public int NearRiverRocks(double x, double z, Vector4[] into, double range = 150)
    {
        var found = new List<(double D, Vector3 R)>();
        foreach (var list in _riverRocks.Values)
            foreach (var r in list)
            {
                double dx = r.X - x, dz = r.Y - z, d = dx * dx + dz * dz;
                if (d < range * range) found.Add((d, r));
            }
        found.Sort((a, b) => a.D.CompareTo(b.D));
        int n = Math.Min(into.Length, found.Count);
        for (int i = 0; i < n; i++)
            into[i] = new Vector4((float)(found[i].R.X - _originX), (float)(found[i].R.Y - _originZ), found[i].R.Z, 0);
        for (int i = n; i < into.Length; i++) into[i] = Vector4.Zero;
        return n;
    }
    // What can be gathered on the level-0 tiles drawn now (D113): loose stones and berry bushes with fruit, by lattice
    // cell, at their world place (E finds the nearest).
    private readonly Dictionary<TileKey, List<(int Layer, long Cx, long Cz, double X, double Y, double Z, int Kind, Transform3D Local)>> _gatherables = new();

    private void RememberGatherables(TileData data)
    {
        var list = new List<(int, long, long, double, double, double, int, Transform3D)>();
        foreach (var r in data.Rocks)
            if (r.Kind == GroundCover.Stone && r.Cell != 0) Add(ObjectRemovals.Stones, r);
        foreach (var p in data.Props)
            if (p.Kind == GroundCover.BerryBush && p.Cell != 0) Add(ObjectRemovals.Berries, p);
        _gatherables[data.Key] = list;

        void Add(int layer, RockInstance r)
        {
            var (cx, cz) = GroundCover.UnpackCell(r.Cell);
            var o = r.Transform.Origin;
            list.Add((layer, cx, cz, data.Key.MinX + o.X, o.Y, data.Key.MinZ + o.Z, r.Kind, r.Transform));
        }
    }

    /// <summary>The gatherables within <paramref name="radius"/> m of (x, z) on the tiles drawn now, nearest first.</summary>
    public List<(int Layer, long Cx, long Cz, double X, double Y, double Z)> GatherablesNear(double x, double z, double radius) =>
        _gatherables.Where(t => _tiles.ContainsKey(t.Key) && t.Key.MinX - radius <= x && x <= t.Key.MinX + t.Key.Size + radius && t.Key.MinZ - radius <= z && z <= t.Key.MinZ + t.Key.Size + radius)
            .SelectMany(t => t.Value)
            .Where(g => (g.X - x) * (g.X - x) + (g.Z - z) * (g.Z - z) <= radius * radius && (_sampler?.Removals.Contains(g.Layer, g.Cx, g.Cz) != true))
            .OrderBy(g => (g.X - x) * (g.X - x) + (g.Z - z) * (g.Z - z)).Select(g => (g.Layer, g.Cx, g.Cz, g.X, g.Y, g.Z)).ToList();

    /// <summary>The meshes a gatherable is drawn with, placed in the world (x, z relative to <paramref name="originX"/>,
    /// <paramref name="originZ"/>): the scan lays a glow over them (Tom: "the items would also glow like animals").</summary>
    public List<(Mesh Mesh, Transform3D At)> GatherableMeshes(int layer, long cx, long cz, double originX, double originZ)
    {
        var found = new List<(Mesh, Transform3D)>();
        foreach (var (key, list) in _gatherables)
            foreach (var g in list)
            {
                if (g.Layer != layer || g.Cx != cx || g.Cz != cz) continue;
                var at = g.Local with { Origin = g.Local.Origin + new Vector3((float)(key.MinX - originX), 0, (float)(key.MinZ - originZ)) };
                if (layer == ObjectRemovals.Stones) found.Add((RockMeshes.Get(g.Kind), at));
                else foreach (var (mesh, part) in _props.Parts(g.Kind)) found.Add((mesh, at * part));
                return found;
            }
        return found;
    }
    private readonly Dictionary<TileKey, long> _tileTriangles = new();
    private readonly Dictionary<TileKey, long> _tileRevision = new();
    private DetailConfig _config;
    private readonly HashSet<TileKey> _desired = new();
    private readonly Dictionary<TileKey, (Task<TileData> Task, long Revision)> _jobs = new();
    private readonly HashSet<TileKey> _failed = new();
    private readonly int _maxJobs = Background.TileJobs;
    private ShaderMaterial _terrain = null!, _farTree = null!;
    private WaterMaterials _water = null!;
    private readonly ShaderMaterial _lava = new() { Shader = LavaShader() };
    private Mesh _grass = null!, _card = null!;
    private TreeCatalog _trees = null!;
    /// <summary>The tree species' models (crowns for the rain, D213).</summary>
    public TreeCatalog Trees => _trees;
    private readonly PropCatalog _props = new();

    /// <summary>The terrain shader: with far mountain shadows from the air map (D154) or as before (same body).</summary>
    private static Shader TerrainShader() => GD.Load<Shader>(GameSettings.AtmoContrast.Index == 1
        ? "res://Game/Rewrite/TerrainAirShadow.gdshader" : "res://Game/Rewrite/Terrain.gdshader");

    public override void _Ready()
    {
        // (swapped in place: every uniform carries over and existing tiles switch at once, as the water's style)
        GameSettings.Changed += s => { if (s == GameSettings.AtmoContrast) _terrain.Shader = TerrainShader(); };
        _terrain = new ShaderMaterial { Shader = TerrainShader() };
        _terrain.SetShaderParameter("rock_tex", RockTextureArray.Get());
        // Ground style (current / Noor's textures): a uniform, switched in place.
        _terrain.SetShaderParameter("ground_tex", GroundTextures.Get());
        _terrain.SetShaderParameter("ground_tex_lin", GroundTextures.Get());
        _terrain.SetShaderParameter("ground_mean", GroundTextures.Means);
        _terrain.SetShaderParameter("st_color", GroundTextures.SaltColor);
        _terrain.SetShaderParameter("st_surface", GroundTextures.SaltSurface);
        _terrain.SetShaderParameter("ground_variety", GameSettings.GroundVariety.F);
        _terrain.SetShaderParameter("ground_relief", GameSettings.GroundRelief.F);
        _terrain.SetShaderParameter("ground_parallax", GameSettings.GroundParallax.F);
        _terrain.SetShaderParameter("ground_style", GameSettings.GroundTextures.Index);
        _terrain.SetShaderParameter("flora_tint", GameSettings.GrassStyle.Index >= 1 ? 1f : 0f);
        _water = new WaterMaterials(WaterShader());
        _water.SetShader(WaterMaterials.River, RiverShader());
        // Tom's foam textures for the river water (D295).
        var riverMat = _water[WaterMaterials.River];
        riverMat.SetShaderParameter("foam_lace", GD.Load<Texture2D>("res://Assets/Water/river_foam_fine_bubble_lace_tiled.png"));
        riverMat.SetShaderParameter("foam_patches", GD.Load<Texture2D>("res://Assets/Water/river_foam_broken_patches_tiled.png"));
        riverMat.SetShaderParameter("foam_streaks", GD.Load<Texture2D>("res://Assets/Water/river_foam_flowing_streaks_tiled.png"));
        riverMat.SetShaderParameter("river_foam_tex", GameSettings.RiverFoam.Index);
        // Water style (classic / experimental): a material per kind of water (D284), the shader swapped in place, so every
        // uniform the atmosphere sets (waves, sun, reflections) carries over and existing tiles switch at once.
        GameSettings.Changed += s =>
        {
            if (s == GameSettings.WaterStyle || s == GameSettings.RiverWater)
                for (int p = 0; p < WaterMaterials.Parts; p++) _water.SetShader(p, p == WaterMaterials.River ? RiverShader() : WaterShader());
            if (s == GameSettings.Lava) _lava.Shader = LavaShader();
            if (s == GameSettings.RiverFoam) _water[WaterMaterials.River].SetShaderParameter("river_foam_tex", GameSettings.RiverFoam.Index);
            if (s == GameSettings.GroundTextures) { _terrain.SetShaderParameter("ground_style", GameSettings.GroundTextures.Index); RockMeshes.ApplyTextures(); }
            if (s == GameSettings.GroundVariety) _terrain.SetShaderParameter("ground_variety", GameSettings.GroundVariety.F);
            if (s == GameSettings.GroundRelief) _terrain.SetShaderParameter("ground_relief", GameSettings.GroundRelief.F);
            if (s == GameSettings.GroundParallax) _terrain.SetShaderParameter("ground_parallax", GameSettings.GroundParallax.F);
            if (s == GameSettings.TreeModels) ReloadTrees();
        };
        TreeModels.Apply();
        _trees = new TreeCatalog();
        Impostors.Bake(this, _trees);
        _field = new TreeField(_trees, Impostors);
        AddChild(_field);
        _farTree = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Rewrite/FarTree.gdshader") };
        _grass = Visuals.GrassMesh();
        // Rewrite look: translucent, breeze-bent grass (the valley game keeps its own tuft material).
        _grass.SurfaceSetMaterial(0, new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Rewrite/Grass.gdshader") });
        // Unit card: x in [-0.5, 0.5], y in [0, 1]; the shader faces it to the camera and scales it per instance.
        var card = new ArrayMesh();
        using (var arrays = new Godot.Collections.Array())
        {
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0), new Vector3(.5f, 1, 0), new Vector3(-.5f, 1, 0) };
            arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back };
            arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
            card.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        }
        // Cards are moved in the vertex shader; give the mesh a generous box so culling never drops them.
        card.CustomAabb = new Aabb(new Vector3(-40, -5, -40), new Vector3(80, 60, 80));
        _card = card;
    }

    public WaterMaterials WaterMaterial => _water;

    /// <summary>The lava sheet's look (setting Lava): the veined lava (D260; "glowing", so a saved "glowing" gets it), or
    /// build 125's, Lava.gdshader.</summary>
    private static Shader LavaShader() => GD.Load<Shader>(GameSettings.Lava.Index == 2 ? "res://Game/Rewrite/Lava.gdshader" : "res://Game/Rewrite/LavaVeins.gdshader");

    /// <summary>The river part's shader (D286): its own river water, or the Water style's (needs the FFT ocean's renderer: on
    /// the old-PC renderer the Water style's).</summary>
    private static Shader RiverShader() => GameSettings.RiverWater.Index == 1 && RenderingServer.GetRenderingDevice() != null
        ? GD.Load<Shader>("res://Game/Rewrite/WaterRiver.gdshader") : WaterShader();

    private static Shader WaterShader() => GD.Load<Shader>(GameSettings.WaterStyle.Index switch
    {
        1 => "res://Game/Rewrite/WaterExperimental.gdshader",
        2 => "res://Game/Rewrite/WaterExperimental2.gdshader",
        3 => RenderingServer.GetRenderingDevice() != null ? "res://Game/Rewrite/WaterExperimental3.gdshader" : "res://Game/Rewrite/WaterExperimental2.gdshader",
        4 => RenderingServer.GetRenderingDevice() != null ? "res://Game/Rewrite/WaterExperimental3A.gdshader" : "res://Game/Rewrite/WaterExperimental2.gdshader",
        5 => RenderingServer.GetRenderingDevice() != null ? "res://Game/Rewrite/WaterExperimental4.gdshader" : "res://Game/Rewrite/WaterExperimental2.gdshader",
        _ => "res://Game/Rewrite/Water.gdshader",
    });

    public void ShowGrid(bool show) => _terrain.SetShaderParameter("show_grid", show);
    public void ShowBiomes(bool show) => _terrain.SetShaderParameter("biome_debug", show ? 1f : 0f);

    public void Configure(TerrainSampler sampler, double originX, double originZ)
    {
        _revision++;
        foreach (var node in _tiles.Values) { RemoveChild(node); node.QueueFree(); }
        foreach (var p in _pendingCollision.Values) p.Body?.Free(); // never added to the scene
        _pendingCollision.Clear();
        _tiles.Clear(); _tileTriangles.Clear(); _tileRevision.Clear(); _failed.Clear(); _desired.Clear(); _gatherables.Clear();
        _config = DetailConfig.For(sampler); Levels = 7 + GameSettings.TerrainDistance.Index;
        _sampler = sampler; _originX = originX; _originZ = originZ; Triangles = 0; Built = 0; MaxCommitMs = 0;
        _field.Configure(sampler, _config, originX, originZ);
        _terrain.SetShaderParameter("sea_level", (float)sampler.Plan.Profile.SeaLevel);
        _terrain.SetShaderParameter("flora_tint", GameSettings.GrassStyle.Index >= 1 ? 1f : 0f);
    }

    /// <summary>
    /// Detail or distance settings changed: rebuild every tile in the background. Old tiles stay on screen until
    /// their replacements are committed, so there are no holes.
    /// </summary>
    public void Refresh()
    {
        _revision++;
        if (_sampler != null) _config = DetailConfig.For(_sampler);
        Levels = 7 + GameSettings.TerrainDistance.Index;
        _failed.Clear();
        if (TreeField.Enabled) _field.Refresh(_config); else _field.Clear();
    }

    /// <summary>The ground changed inside a world rectangle (terrain edit): rebuild the tiles there at the nearest
    /// levels (coarser tiles would barely change). Old tiles stay until replaced.</summary>
    public void Invalidate(double minX, double minZ, double maxX, double maxZ, int maxLevel = 2)
    {
        InvalidateTiles(minX, minZ, maxX, maxZ, maxLevel);
        _field.Invalidate(minX, minZ, maxX, maxZ);
    }

    /// <summary>One tree is gone (felled, or drawn on its own while it is chopped). With the plant library its instance is
    /// taken out at once and only the collision tile under it is built again; else everything around it is.</summary>
    public void HideTree(in Vegetation.LatticeTree t)
    {
        if (_field.HideTree(t)) InvalidateTiles(t.X - 1, t.Z - 1, t.X + 1, t.Z + 1, 0);
        else Invalidate(t.X - 8, t.Z - 8, t.X + 8, t.Z + 8);
    }

    private void InvalidateTiles(double minX, double minZ, double maxX, double maxZ, int maxLevel)
    {
        foreach (var key in _tiles.Keys)
            if (key.Level <= maxLevel && key.MinX <= maxX && key.MinX + key.Size >= minX && key.MinZ <= maxZ && key.MinZ + key.Size >= minZ)
            {
                _tileRevision[key] = -1;
                if (_jobs.TryGetValue(key, out var job)) _jobs[key] = (job.Task, -1);
            }
    }

    /// <summary>
    /// Tree models changed (D303): a new tree catalogue, impostors baked anew from it and a new tree field; the tiles
    /// rebuild with the new models (old ones stay on screen until replaced).
    /// </summary>
    private void ReloadTrees()
    {
        TreeModels.Apply();
        _trees = new TreeCatalog();
        Impostors = new TreeImpostors();
        Impostors.Bake(this, _trees);
        RemoveChild(_field); _field.QueueFree();
        _field = new TreeField(_trees, Impostors);
        AddChild(_field);
        if (_sampler != null) _field.Configure(_sampler, _config, _originX, _originZ);
        Refresh();
    }

    /// <summary>Move the float origin; every resident tile is repositioned (no rebuild).</summary>
    public void Rebase(double originX, double originZ)
    {
        _originX = originX; _originZ = originZ;
        foreach (var (key, node) in _tiles) node.Position = new Vector3((float)(key.MinX - _originX), 0, (float)(key.MinZ - _originZ));
        _field.Rebase(originX, originZ);
    }

    /// <summary>True once a collision tile under (x, z) is resident.</summary>
    public bool HasGround(double x, double z)
    {
        var key = new TileKey(0, (long)Math.Floor(x / TileBuilder.BaseTile), (long)Math.Floor(z / TileBuilder.BaseTile));
        return _tiles.ContainsKey(key) && (!_pendingCollision.TryGetValue(key, out var p) || p.GroundDone);
    }

    public void Update(double px, double pz)
    {
        if (_sampler == null) return;
        _field.Update(px, pz);
        Desired(px, pz);
        var timer = Stopwatch.StartNew();
        CommitMeshMs = CommitCollisionMs = CommitObjectsMs = CommitEnterMs = CommitGroundMs = 0;

        // Commit finished builds, nearest levels first, within a frame budget.
        foreach (var key in _jobs.Where(j => j.Value.Task.IsCompleted).Select(j => j.Key).OrderBy(k => k.Level).ToList())
        {
            if (timer.Elapsed.TotalMilliseconds > 6) break;
            var (task, revision) = _jobs[key];
            _jobs.Remove(key);
            if (task.IsFaulted) { _failed.Add(key); GD.PushError(task.Exception?.ToString() ?? "tile build failed"); continue; }
            if (revision != _revision || !_desired.Contains(key)) continue;
            var commit = Stopwatch.StartNew();
            _riverRocks.Remove(key); // (before the commit, which records the new tile's)
            var node = Commit(task.Result);
            LastBuildMs = task.Result.BuildMs;
            if (_tiles.Remove(key, out var old)) { RemoveChild(old); old.QueueFree(); Triangles -= _tileTriangles[key]; }
            long enter = Stopwatch.GetTimestamp();
            AddChild(node);
            CommitEnterMs += Stopwatch.GetElapsedTime(enter).TotalMilliseconds;
            _tiles[key] = node; _tileRevision[key] = revision;
            if (key.Level == 0) RememberGatherables(task.Result);
            long tris = task.Result.Indices.Length / 3;
            _tileTriangles[key] = tris; Triangles += tris; Built++;
            LastCommitMs = commit.Elapsed.TotalMilliseconds; MaxCommitMs = Math.Max(MaxCommitMs, LastCommitMs);
        }
        // Collision for committed level-0 tiles: the nearest every frame, more while there is time left.
        if (_pendingCollision.Count > 0)
        {
            foreach (var key in _pendingCollision.Keys.OrderBy(k => Distance(k, px, pz)).ToList())
            {
                var p = _pendingCollision[key];
                if (!GodotObject.IsInstanceValid(p.Root) || !_tiles.TryGetValue(key, out var current) || current != p.Root) { DropCollision(key); continue; }
                // The same collision as build 43 (Tom, build 44: heightmap ground and server-side shapes made rocks push
                // the player back and let the player walk up slopes that could not be climbed before): triangle shapes
                // for the ground, a CollisionShape3D per trunk, rock, log and bush. Only *when* it is built changed:
                // after the tile appears, in pieces, nearest tile first; the ground under the player waits for it.
                // At least one small step per frame (a ground piece or a batch of objects, ~1 ms), more while the
                // frame's budget lasts. (Build 47 tried "only the player's tile over budget": on a slow PC the other
                // tiles starved while new terrain kept arriving.)
                bool Over() => CommitCollisionMs > 0 && timer.Elapsed.TotalMilliseconds > 8;
                var faces = p.Data.CollisionFaces!;
                int pieces = (faces.Length / 3 + GroundPieceTriangles - 1) / GroundPieceTriangles;
                while (p.Next < pieces)
                {
                    if (Over()) goto budget;
                    long t0 = Stopwatch.GetTimestamp();
                    p.Body ??= new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
                    int start = p.Next * GroundPieceTriangles * 3, count = Math.Min(GroundPieceTriangles * 3, faces.Length - start);
                    p.Body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = faces[start..(start + count)], BackfaceCollision = true } });
                    p.Next++;
                    double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                    CommitGroundMs += ms; CommitCollisionMs += ms;
                }
                if (!p.GroundDone)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    p.Root.AddChild(p.Body);
                    p.GroundDone = true;
                    p.Objects = ObjectCollision.Shapes(p.Data).GetEnumerator();
                    CommitCollisionMs += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                }
                while (true)
                {
                    if (Over()) goto budget;
                    long t0 = Stopwatch.GetTimestamp();
                    bool more = true;
                    for (int i = 0; i < ObjectBatch && (more = p.Objects!.MoveNext()); i++) p.Body!.AddChild(p.Objects.Current);
                    CommitCollisionMs += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                    if (!more) { p.Objects!.Dispose(); _pendingCollision.Remove(key); break; }
                }
            }
            budget:;
        }
        FrameCommitMs = timer.Elapsed.TotalMilliseconds;

        // Schedule missing tiles: finest level first, then nearest.
        var missing = _desired.Where(k => (!_tiles.ContainsKey(k) || _tileRevision[k] != _revision) && !_failed.Contains(k)).ToList();
        Missing = missing.Count;
        if (_jobs.Count < _maxJobs)
        {
            var sampler = _sampler; long revision = _revision; var config = _config;
            foreach (var key in missing.Where(k => !_jobs.ContainsKey(k) || _jobs[k].Revision != _revision)
                         .OrderBy(k => k.Level).ThenBy(k => Distance(k, px, pz)).Take(_maxJobs - _jobs.Count))
            {
                if (_jobs.TryGetValue(key, out var stale)) { if (!stale.Task.IsCompleted) continue; _jobs.Remove(key); }
                _jobs[key] = (Background.Run(() => TileBuilder.Build(sampler, key, config)), revision);
            }
        }

        // Drop tiles that are no longer wanted once everything wanted is on screen (no holes while moving).
        if (Missing == 0)
            foreach (var key in _tiles.Keys.Where(k => !_desired.Contains(k)).ToList())
            {
                var node = _tiles[key]; RemoveChild(node); node.QueueFree(); DropCollision(key);
                _tiles.Remove(key); Triangles -= _tileTriangles[key]; _tileTriangles.Remove(key); _tileRevision.Remove(key); _gatherables.Remove(key); _riverRocks.Remove(key);
            }
    }

    private static double Distance(TileKey k, double px, double pz)
    {
        double cx = k.MinX + k.Size / 2, cz = k.MinZ + k.Size / 2;
        return Math.Max(Math.Abs(cx - px), Math.Abs(cz - pz));
    }

    /// <summary>
    /// Nested rings. Top level: (2R+1)² tiles around the player. Every level below fills the 3×3 hole around the
    /// player's tile of the level above with its 6×6 children; level 0 keeps its whole 6×6 region.
    /// </summary>
    private void Desired(double px, double pz)
    {
        _desired.Clear();
        int top = Levels - 1;
        double size = TileBuilder.BaseTile * (1L << top);
        long cx = (long)Math.Floor(px / size), cz = (long)Math.Floor(pz / size);
        long x0 = cx - TopRadius, x1 = cx + TopRadius, z0 = cz - TopRadius, z1 = cz + TopRadius;
        // The hole each level leaves for the next finer one: ±1 tile (build 32) up to ±4 (Terrain detail range): a
        // finer level then covers (4k+2)² children instead of 6×6, so every detail level reaches farther.
        int k = Math.Clamp((int)Math.Round(GameSettings.TerrainDetail.Value), 1, 4);
        for (int level = top; level >= 0; level--)
        {
            size = TileBuilder.BaseTile * (1L << level);
            cx = (long)Math.Floor(px / size); cz = (long)Math.Floor(pz / size);
            for (long z = z0; z <= z1; z++)
                for (long x = x0; x <= x1; x++)
                {
                    bool hole = level > 0 && Math.Abs(x - cx) <= k && Math.Abs(z - cz) <= k;
                    if (!hole) _desired.Add(new TileKey(level, x, z));
                }
            // Next finer level covers this level's hole exactly.
            x0 = 2 * (cx - k); x1 = 2 * (cx + k) + 1; z0 = 2 * (cz - k); z1 = 2 * (cz + k) + 1;
        }
    }

    private Node3D Commit(TileData data)
    {
        var key = data.Key;
        long stage = Stopwatch.GetTimestamp();
        var root = new Node3D { Name = $"T{key.Level}_{key.X}_{key.Z}", Position = new Vector3((float)(key.MinX - _originX), 0, (float)(key.MinZ - _originZ)) };
        if (data.TerrainArrays == null) data.PrepareSurfaces(); // normally done by the builder thread
        using (var arrays = data.TerrainArrays!)
        {
            var mesh = new ArrayMesh();
            const int rgbaFloat = (int)Mesh.ArrayCustomFormat.RgbaFloat;
            var format = (Mesh.ArrayFormat)(((long)rgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift) | ((long)rgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift)
                | ((long)rgbaFloat << (int)Mesh.ArrayFormat.FormatCustom2Shift) | ((long)rgbaFloat << (int)Mesh.ArrayFormat.FormatCustom3Shift));
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, format);
            root.AddChild(new MeshInstance3D
            {
                Mesh = mesh, MaterialOverride = _terrain,
                // (rays in open air, D149: mountains up to ~3 km away shade the ground and the near air too)
                CastShadow = key.Level <= (GameSettings.AirRays.Index > 0 ? 3 : 1) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        if (data.Water is { } water && water.Indices.Length > 0 && data.WaterArrays is { } parts)
        {
            // A surface per part (sea, river, lake: D284), each with its kind's material.
            var mesh = new ArrayMesh();
            bool shore = data.WaterShore is { } s && s.Length == water.Vertices.Length * 4;
            for (int p = 0; p < parts.Length; p++)
            {
                if (parts[p] is not { } arrays) continue;
                using (arrays)
                {
                    if (shore)
                        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null,
                            (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
                    else mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                }
                mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, _water[p]);
            }
            root.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        if (data.Lava is { } lavaSheet && lavaSheet.Indices.Length > 0 && data.LavaArrays is { } lavaArrays)
        {
            // The lava sheet (D257): its own surface over an active volcano's lava, like the water's.
            using (lavaArrays)
            {
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, lavaArrays);
                root.AddChild(new MeshInstance3D { Name = "Lava", Mesh = mesh, MaterialOverride = _lava, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
        }
        CommitMeshMs += Stopwatch.GetElapsedTime(stage).TotalMilliseconds;
        stage = Stopwatch.GetTimestamp();
        // Collision is built afterwards, nearest tile first, a little per frame (round 30c: building it here made
        // every level-0 tile a 10–36 ms stall while moving).
        DropCollision(key); // a rebuilt tile replaces the old one's unfinished collision
        if (data.CollisionFaces != null) _pendingCollision[key] = new PendingCollisionTile(root, data);
        CommitCollisionMs += Stopwatch.GetElapsedTime(stage).TotalMilliseconds;
        stage = Stopwatch.GetTimestamp();
        root.SetMeta("cards", data.FarTrees.Count); // (benchmark counts)
        // With the tree field the tile's trees are only for collision; the field draws them.
        if (!TreeField.Enabled) root.SetMeta("trees", data.Trees.Count);
        if (data.Trees.Count > 0 && !TreeField.Enabled) _trees.Instance(root, data.Trees, key.Level >= 2 ? 2 : 1, key.Level == 0 && GameSettings.Shadows.Index > 0,
            key.Level >= 2 ? RenderLayers.TreesFar : RenderLayers.TreesNear);
        GrassCommitted += data.Grass.Count; RocksCommitted += data.Rocks.Count; PropsCommitted += data.Props.Count; FarTreesCommitted += data.FarTrees.Count;
        // Grass and plant shadows (option): only where the sun casts any.
        var plantShadows = GameSettings.PlantShadows.On && GameSettings.Shadows.Index > 0
            ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        if (data.Grass.Count > 0)
            root.AddChild(Multi(_grass, data.Grass.ToArray(), plantShadows, GameSettings.GrassDistance.F, layer: RenderLayers.Plants));
        if (data.Reeds.Count > 0)
            root.AddChild(Multi(_grass, data.Reeds.ToArray(), plantShadows, GameSettings.GrassDistance.F * 1.3f, layer: RenderLayers.Plants));
        if (data.Flora.Count > 0)
        {
            // Land grass, shore plants, floating leaves and underwater plants: one draw each, all sprites in one array.
            float grass = GameSettings.GrassDistance.F, scatter = GameSettings.ScatterDistance.F;
            // Floating and underwater plants in 32 m quarters: a visibility range is measured from the node, so one
            // node per 64 m tile switched a whole lake bed off at once (Tom, build 28: "in the lake they disappear").
            int Kind(FloraInstance f) => f.Species <= Flora.WheatGolden ? 0 : f.Species <= Flora.Flowering ? 1 : Flora.All[f.Species].Form == Flora.Form.Floating ? 2 : 3;
            int Quarter(FloraInstance f) => Kind(f) < 2 ? 0 : (f.Transform.Origin.X >= 32 ? 1 : 0) + (f.Transform.Origin.Z >= 32 ? 2 : 0);
            foreach (var group in data.Flora.GroupBy(f => (Kind(f), Quarter(f))))
            {
                var items = group.ToArray();
                int kind = group.Key.Item1;
                // (floors: at view.scatter 0.6 the underwater range was 42 m, and turning the camera, which orbits
                // the player, moved it across that line — Tom's dumps 20261007-122642/122651)
                float range = kind switch { 0 => grass, 1 => grass * 1.3f, 2 => Math.Max(100, 180 * scatter), _ => Math.Max(70, 110 * scatter) };
                if (CoverPlants.Active) { CoverPlants.AddTo(root, items, kind == 3 ? 2 : kind == 2 ? 0 : 1, range, kind < 2 ? plantShadows : GeometryInstance3D.ShadowCastingSetting.Off); continue; }
                root.AddChild(MultiFlora(kind == 2 ? Flora.Flat() : Flora.Upright(), items, kind == 3 ? 2 : kind == 2 ? 0 : 1, range,
                    kind < 2 ? plantShadows : GeometryInstance3D.ShadowCastingSetting.Off));
            }
            GrassCommitted += data.Flora.Count;
        }
        foreach (var kind in data.Drapes.GroupBy(d => d.Kind))
            root.AddChild(Multi(PlaceholderPlants.Drape(kind.Key), kind.Select(d => d.Transform).ToArray(), GeometryInstance3D.ShadowCastingSetting.Off,
                160 * GameSettings.ScatterDistance.F, layer: RenderLayers.Plants));
        foreach (var kind in data.WetPlants.GroupBy(d => d.Kind))
            root.AddChild(Multi(PlaceholderPlants.WetPlant(kind.Key), kind.Select(d => d.Transform).ToArray(), GeometryInstance3D.ShadowCastingSetting.Off,
                (kind.Key == PlaceholderPlants.BogShrub ? 220 : 150) * GameSettings.ScatterDistance.F, layer: RenderLayers.Plants));
        if (data.RiverRocks.Count > 0) _riverRocks[data.Key] = data.RiverRocks; else _riverRocks.Remove(data.Key);
        foreach (var kind in data.Rocks.GroupBy(r => r.Kind))
            root.AddChild(Multi(RockMeshes.Get(kind.Key), kind.Select(r => r.Transform).ToArray(),
                // (cliff rocks cast none: they sit in their cliff's own shadow, and casting cost 53 → 38 FPS at a headland, D272)
                kind.Key == GroundCover.Stone || (kind.Key >= GroundCover.CliffRock && kind.Key < GroundCover.Formation) ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
                kind.Key == GroundCover.Stone ? 90 * GameSettings.ScatterDistance.F : kind.Key == GroundCover.Rock ? 400 * GameSettings.ScatterDistance.F : 0,
                kind.Select(r => r.Tint.A > 0 ? r.Tint : Colors.White).ToArray(), RenderLayers.Rocks));
        foreach (var kind in data.Props.GroupBy(p => p.Kind))
        {
            var transforms = kind.Select(p => p.Transform).ToArray();
            foreach (var (mesh, part) in _props.Parts(kind.Key))
                root.AddChild(Multi(mesh, transforms.Select(t => t * part).ToArray(),
                    key.Level == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, 260 * GameSettings.ScatterDistance.F,
                    layer: RenderLayers.Rocks));
        }
        if (data.FarTrees.Count > 0)
        {
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = _card };
            var far = data.FarTrees;
            MultiMeshFill.Fill(multi, far.Count, i => new Transform3D(Basis.Identity.Scaled(new Vector3(1, far[i].Height, 1)), far[i].Position),
                custom: i => new Color(far[i].Crown.R, far[i].Crown.G, far[i].Crown.B, far[i].Conifer ? 1 : 0));
            root.AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = _farTree, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = RenderLayers.TreeCards });
        }
        CommitObjectsMs += Stopwatch.GetElapsedTime(stage).TotalMilliseconds;
        return root;
    }

    private static MultiMeshInstance3D Multi(Mesh mesh, Transform3D[] transforms, GeometryInstance3D.ShadowCastingSetting shadows, float visibleTo, Color[]? colours = null,
        uint layer = RenderLayers.Objects)
    {
        // Visibility ranges are measured from the node's origin, and tile roots sit at sea level (possibly hundreds of
        // metres below the ground): place the node at the centre of its instances instead.
        var centre = Vector3.Zero;
        foreach (var t in transforms) centre += t.Origin;
        if (transforms.Length > 0) centre /= transforms.Length;
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours != null, Mesh = mesh };
        MultiMeshFill.Fill(multi, transforms.Length, i => transforms[i].Translated(-centre), colours != null ? i => colours[i] : null);
        var node = new MultiMeshInstance3D { Multimesh = multi, CastShadow = shadows, Position = centre, Layers = layer };
        if (visibleTo > 0) { node.VisibilityRangeEnd = visibleTo; node.VisibilityRangeEndMargin = 15; node.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self; }
        return node;
    }

    /// <summary>Plant sprites with per-instance tint (colour) and custom data (texture layer, motion kind, phase).</summary>
    private static MultiMeshInstance3D MultiFlora(Mesh mesh, FloraInstance[] items, int motion, float visibleTo,
        GeometryInstance3D.ShadowCastingSetting shadows = GeometryInstance3D.ShadowCastingSetting.Off)
    {
        var centre = Vector3.Zero;
        foreach (var f in items) centre += f.Transform.Origin;
        centre /= items.Length;
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
        MultiMeshFill.Fill(multi, items.Length, i => items[i].Transform.Translated(-centre), i => items[i].Tint,
            i => new Color(items[i].Species, motion, (float)Hashing.Unit(Hashing.Mix((ulong)i * 2654435761UL + (ulong)items[i].Species)), 0));
        var node = new MultiMeshInstance3D { Multimesh = multi, CastShadow = shadows, Position = centre, Layers = RenderLayers.Plants };
        if (visibleTo > 0) { node.VisibilityRangeEnd = visibleTo; node.VisibilityRangeEndMargin = 12; node.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self; }
        return node;
    }

    public override void _ExitTree()
    {
        _revision++;
        foreach (var (task, _) in _jobs.Values) _ = task.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        // Let running tile builds finish (a few ms each) so no worker is inside managed code while the engine shuts
        // down (an intermittent exit-time crash seen once under Wine).
        var running = _jobs.Values.Select(j => j.Task).Where(t => !t.IsCompleted).ToArray();
        try { if (running.Length > 0) Task.WaitAll(running, 3000); } catch (AggregateException) { }
        // Collision bodies still being built are not in the scene: free them (a leaked physics body at exit).
        foreach (var key in _pendingCollision.Keys.ToList()) DropCollision(key);
    }
}

/// <summary>
/// Render layers of the world's objects. Layer 1 is terrain and water, the only layer tool previews project onto. Each
/// kind of object has its own layer, so the benchmark can hide one kind at a time through the camera's cull mask, with
/// no rebuild, and measure what it costs.
/// </summary>
public static class RenderLayers
{
    public const uint Terrain = 1, Objects = 2, TreesNear = 4, TreesFar = 8, TreeCards = 16, Plants = 32, Rocks = 64, TreeImpostors = 128;
}

/// <summary>Tree meshes per species and LOD, extracted once from the woodland pack (or built for placeholder plants) and
/// drawn with MultiMesh.</summary>
public sealed class TreeCatalog
{
    private readonly Dictionary<(int Species, int Lod), List<(Mesh Mesh, Transform3D Transform)>> _parts = new();

    public List<(Mesh Mesh, Transform3D Transform)> PartsOf(int species, int lod) => Parts(species, lod);

    private readonly Dictionary<int, (float Radius, float Low)> _crowns = new();

    /// <summary>
    /// A species' crown at scale 1 (D213, rain under trees): its radius (the model's half width, a little in) and the
    /// height of its underside (~30 % of the tree's height, at least 1.6 m), from the detailed model's bounds.
    /// </summary>
    public (float Radius, float Low) CrownOf(int species)
    {
        if (_crowns.TryGetValue(species, out var c)) return c;
        var box = new Aabb();
        bool first = true;
        foreach (var (mesh, xf) in Parts(species, 0))
        {
            var b = xf * mesh.GetAabb();
            box = first ? b : box.Merge(b);
            first = false;
        }
        float height = box.End.Y, half = Math.Max(box.Size.X, box.Size.Z) * .5f;
        return _crowns[species] = first ? (2.5f, 2.5f) : (half * .85f, Math.Max(1.6f, height * .3f));
    }

    private static readonly Dictionary<Material, Material> Barks = new();

    /// <summary>The pack's bark material as TreeBark.gdshader (same texture and tint), so trunks hand over to the
    /// impostors with the leaves (round 30). Leaves already use the shared canopy shader, which fades too.</summary>
    private static Material Rewrite(Material material)
    {
        if (material is not BaseMaterial3D b) return material;
        if (Barks.TryGetValue(material, out var done)) return done;
        // (the species pack's "<species> | wood": smooth filtering, D303)
        string shader = b.ResourceName.EndsWith("| wood") ? "res://Game/Rewrite/TreeBarkSmooth.gdshader" : "res://Game/Rewrite/TreeBark.gdshader";
        var bark = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        bark.SetShaderParameter("has_texture", b.AlbedoTexture != null);
        if (b.AlbedoTexture != null) bark.SetShaderParameter("albedo_tex", b.AlbedoTexture);
        bark.SetShaderParameter("tint", b.AlbedoColor);
        return Barks[material] = bark;
    }

    private List<(Mesh, Transform3D)> Parts(int species, int lod)
    {
        if (_parts.TryGetValue((species, lod), out var parts)) return parts;
        if (PlantLibrary.Active && PlantLibrary.Model(species) is { } plant)
        {
            // (one mesh, one material a level; without PlantField's hand-overs: tiles, impostor bake, a tree on its own)
            int level = Math.Min(lod, plant.Levels.Length - 1);
            var whole = (Mesh)plant.Levels[level].Mesh.Duplicate();
            whole.SurfaceSetMaterial(0, plant.Alone[level]);
            return _parts[(species, lod)] = new() { (whole, new Transform3D(Basis.FromScale(Vector3.One * plant.Fit), Vector3.Zero)) };
        }
        if (PlaceholderPlants.Has(Vegetation.Species[species]) && !TreeModels.Replaced(Vegetation.Species[species]))
            return _parts[(species, lod)] = PlaceholderPlants.Build(Vegetation.Species[species], lod);
        parts = new List<(Mesh, Transform3D)>();
        var tree = WoodlandAssets.Tree(Vegetation.Species[species]);
        foreach (var source in WoodlandAssets.Meshes(tree.Levels[lod]))
        {
            var mesh = (Mesh)source.Mesh.Duplicate();
            for (int s = 0; s < mesh.GetSurfaceCount(); s++) mesh.SurfaceSetMaterial(s, Rewrite(source.GetActiveMaterial(s)));
            Transform3D transform = source.Transform; Node? parent = source.GetParent();
            while (parent is Node3D p && p != tree) { transform = p.Transform * transform; parent = p.GetParent(); }
            parts.Add((mesh, transform));
        }
        tree.Free();
        _parts[(species, lod)] = parts;
        return parts;
    }

    public void Instance(Node3D root, List<TreeInstance> trees, int lod, bool shadows, uint layer = RenderLayers.TreesNear)
    {
        foreach (var group in trees.GroupBy(t => t.Species))
        {
            var transforms = group.Select(t => t.Transform).ToArray();
            foreach (var (mesh, part) in Parts(group.Key, lod))
            {
                var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
                var p = part;
                MultiMeshFill.Fill(multi, transforms.Length, i => transforms[i] * p);
                root.AddChild(new MultiMeshInstance3D
                {
                    Multimesh = multi, Layers = layer,
                    CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
    }
}
