using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Thornwake.WorldGen;

namespace Thornwake.Rewrite;

/// <summary>
/// The 3D trees of the plant library (docs/VEGETATION_MIGRATION.md), in 64 m cells round the camera. A cell's trees are
/// one instance buffer per species; the cell exists on the GPU only at the levels some tree in it may need, and the shader
/// (TreePlant.gdshader) keeps the right level tree by tree — so the detailed models are drawn for the trees that need
/// them, not for every tree of a cell that touches the ring. Drawn through the RenderingServer: no scene nodes.
/// * Shadows: a stand-in (the lightest model, shadow only) up to where the middle level ends, sun-facing cards beyond.
/// * Felling one tree zeroes its instance (<see cref="Hide"/>); the cell is not built again.
/// * Beyond the 3D range the same trees are TreeField's impostors.
/// The trees are Vegetation.Trees, as everywhere: this class only draws them.
/// </summary>
public sealed class PlantField : IDisposable
{
    private const int Level = 0;                    // TileKey level: 64 m cells
    private const float LargestScale = 1.6f;        // the biggest a tree's own scale gets (switch distances grow with it)
    private const float SmallestScale = .5f;

    private readonly Rid _scenario;
    private readonly TreeImpostors _impostors;
    private readonly Dictionary<TileKey, Cell> _cells = new();
    private readonly HashSet<TileKey> _wanted = new();
    private readonly PlantModel?[] _models;
    private double _originX, _originZ;
    private uint _hiddenLayers, _unshadowedLayers;

    public int Missing { get; private set; }
    public int Pending { get; private set; }
    public long Trees { get; private set; }
    /// <summary>Instance batches on the GPU now, and their triangles if every instance were drawn (benchmark).</summary>
    public int Batches => _cells.Values.Sum(c => c.Drawn.Count);

    /// <summary>One species inside one cell: 12 floats an instance (a multimesh's row-major transform), relative to the cell's centre.</summary>
    private sealed record Patch(int Species, float[] Transforms, (long X, long Z)[] Ids);
    private sealed record Content(List<Patch> Patches, float Low, float High, int Count);

    private enum Kind { Level0, Level1, Level2, Shadow, Card }

    private sealed class Cell
    {
        public Task<Content>? Job;
        public Content? Content;
        public bool Stale;      // the ground, a setting or a tree changed: build again (what is drawn stays until then)
        public readonly Dictionary<(int Patch, Kind Kind), (Rid Mesh, Rid Instance)> Drawn = new();
    }

    public PlantField(Rid scenario, TreeImpostors impostors)
    {
        _scenario = scenario; _impostors = impostors;
        _models = Enumerable.Range(0, Vegetation.Species.Length).Select(PlantLibrary.Model).ToArray();
    }

    /// <summary>Whether the library has a model for every slot (else TreeField keeps drawing the 3D trees).</summary>
    public bool Complete => _models.All(m => m != null);

    private static Vector2 Centre(TileKey k) => new((float)(k.MinX + k.Size / 2), (float)(k.MinZ + k.Size / 2));
    private Transform3D Place(TileKey k) => new(Basis.Identity, new Vector3((float)(k.MinX + k.Size / 2 - _originX), 0, (float)(k.MinZ + k.Size / 2 - _originZ)));

    public void Rebase(double originX, double originZ)
    {
        _originX = originX; _originZ = originZ;
        foreach (var (key, cell) in _cells)
            foreach (var (_, instance) in cell.Drawn.Values) RenderingServer.InstanceSetTransform(instance, Place(key));
    }

    public void Invalidate(double minX, double minZ, double maxX, double maxZ)
    {
        foreach (var (key, c) in _cells)
            if (key.MinX <= maxX && key.MinX + key.Size >= minX && key.MinZ <= maxZ && key.MinZ + key.Size >= minZ) c.Stale = true;
    }

    /// <summary>A setting changed: the models and batches anew, the same trees.</summary>
    public void Refresh()
    {
        for (int s = 0; s < _models.Length; s++) _models[s] = PlantLibrary.Model(s);
        foreach (var cell in _cells.Values) Free(cell);
    }

    /// <summary>Takes one tree out of what is drawn, at once. (Cells built from now on leave it out: Removals, Hidden.)</summary>
    public void Hide(long cx, long cz, double x, double z)
    {
        var key = new TileKey(Level, (long)Math.Floor(x / TileBuilder.BaseTile), (long)Math.Floor(z / TileBuilder.BaseTile));
        if (!_cells.TryGetValue(key, out var cell)) return;
        if (cell.Job != null) cell.Stale = true; // (it may have looked before the tree was marked)
        if (cell.Content is not { } content) return;
        for (int p = 0; p < content.Patches.Count; p++)
        {
            int i = Array.IndexOf(content.Patches[p].Ids, (cx, cz));
            if (i < 0) continue;
            float[] t = content.Patches[p].Transforms;
            foreach (int k in new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10 }) t[i * 12 + k] = 0;
            var nothing = new Transform3D(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), new Vector3(t[i * 12 + 3], t[i * 12 + 7], t[i * 12 + 11]));
            foreach (var ((patch, _), (mesh, _)) in cell.Drawn) if (patch == p) RenderingServer.MultimeshInstanceSetTransform(mesh, i, nothing);
            return;
        }
    }

    private double _lastX, _lastZ;
    private float _lastY;
    private int _idle;

    /// <param name="camera">World position of the camera (levels are chosen from it).</param>
    public void Update(TerrainSampler sampler, DetailConfig config, double camX, float camY, double camZ, float range, double budgetMs)
    {
        // Nothing left to build and the camera (nearly) where it was: eight frames in nine there is nothing to do (0.6 ms a
        // frame in a forest). The ninth sees what else may have changed: settings, a felled tree, an edited tile.
        var here = new Vector3((float)(camX - _lastX), camY - _lastY, (float)(camZ - _lastZ));
        if (Missing == 0 && Pending == 0 && here.LengthSquared() < .25f && ++_idle < 9) return;
        _idle = 0; _lastX = camX; _lastY = camY; _lastZ = camZ;
        var timer = Stopwatch.StartNew();
        double size = TileBuilder.BaseTile;
        _wanted.Clear();
        for (long z = (long)Math.Floor((camZ - range) / size); z <= (long)Math.Floor((camZ + range) / size); z++)
            for (long x = (long)Math.Floor((camX - range) / size); x <= (long)Math.Floor((camX + range) / size); x++)
            {
                var key = new TileKey(Level, x, z);
                if (Flat(key, camX, camZ).Near <= range) _wanted.Add(key);
            }
        int building = _cells.Values.Count(c => c.Job is { IsCompleted: false }), missing = 0;
        bool late = false;
        // Nearest first, so the ground at your feet never waits for the horizon.
        foreach (var key in _wanted.OrderBy(k => Flat(k, camX, camZ).Near))
        {
            if (!_cells.TryGetValue(key, out var cell)) _cells[key] = cell = new Cell { Stale = true };
            if (cell.Job is { IsCompleted: true } done)
            {
                if (done.IsFaulted) { GD.PushError(done.Exception?.ToString() ?? "plant cell failed"); cell.Job = null; }
                else if (cell.Stale) cell.Job = null; // changed while it was built: once more
                else if (!late)
                {
                    cell.Job = null;
                    Trees += done.Result.Count - (cell.Content?.Count ?? 0);
                    Free(cell); cell.Content = done.Result;
                }
            }
            if (cell.Stale && cell.Job == null && building < Background.CellJobs)
            {
                cell.Stale = false; building++;
                cell.Job = Background.Run(() => Build(sampler, config, key));
            }
            if (cell.Content == null || cell.Stale || cell.Job != null) missing++;
            if (cell.Content is { } content && !late && !Refresh(key, cell, content, camX, camY, camZ, timer, budgetMs)) { late = true; }
            if (late) missing++;
        }
        Missing = missing; Pending = building;
        foreach (var key in _cells.Keys.Where(k => !_wanted.Contains(k) && Flat(k, camX, camZ).Near > range + 32).ToList())
        {
            var cell = _cells[key];
            Trees -= cell.Content?.Count ?? 0;
            Free(cell); _cells.Remove(key);
        }
    }

    private Content Build(TerrainSampler sampler, DetailConfig config, TileKey key)
    {
        var trees = Vegetation.Trees(sampler, key, config);
        float half = (float)key.Size / 2, low = float.MaxValue, high = float.MinValue;
        var patches = new List<Patch>();
        foreach (var group in trees.GroupBy(t => t.Species))
        {
            var list = group.ToArray();
            var fit = Vector3.One * _models[group.Key]!.Fit;
            var buffer = new float[list.Length * 12];
            for (int i = 0; i < list.Length; i++)
            {
                var t = list[i].Transform;
                t.Origin -= new Vector3(half, 0, half);
                low = Math.Min(low, t.Origin.Y); high = Math.Max(high, t.Origin.Y);
                MultiMeshFill.Put(buffer, i * 12, new Transform3D(t.Basis.Scaled(fit), t.Origin));
            }
            patches.Add(new Patch(group.Key, buffer, list.Select(t => (t.Cx, t.Cz)).ToArray()));
        }
        return new Content(patches, low, high, trees.Count);
    }

    /// <summary>Creates and frees batches as the camera moves; false when the frame's budget ran out first.</summary>
    private bool Refresh(TileKey key, Cell cell, Content content, double camX, float camY, double camZ, Stopwatch timer, double budgetMs)
    {
        if (content.Count == 0) return true;
        var (near, far) = Flat(key, camX, camZ);
        float dy = Math.Max(Math.Max(content.Low - camY, camY - content.High), 0), fy = Math.Max(Math.Abs(camY - content.Low), Math.Abs(camY - content.High));
        near = MathF.Sqrt(near * near + dy * dy); far = MathF.Sqrt(far * far + fy * fy);
        bool shadows = GameSettings.Shadows.Index > 0, reach = GameSettings.ShadowDistance.Index > 0;
        int beyond = GameSettings.FarTreeShadows.Index; // 0 models, 1 cards, 2 none
        for (int p = 0; p < content.Patches.Count; p++)
        {
            var model = _models[content.Patches[p].Species]!;
            float large = model.Fit * LargestScale, small = model.Fit * SmallestScale;
            for (int l = 0; l < model.Levels.Length; l++)
                if (!Want((Kind)(3 - model.Levels.Length + l), far > model.Levels[l].From * small * .9f && near < model.Levels[l].To * large)) return false;
            if (!Want(Kind.Shadow, shadows && near < model.ShadowTo * large)) return false;
            if (!Want(Kind.Card, shadows && reach && beyond == 1 && far > model.ShadowTo * small)) return false;

            bool Want(Kind kind, bool needed)
            {
                bool drawn = cell.Drawn.TryGetValue((p, kind), out var rids);
                if (needed == drawn) return true;
                if (!needed) { Free(rids); cell.Drawn.Remove((p, kind)); return true; }
                if (timer.Elapsed.TotalMilliseconds > budgetMs) return false;
                cell.Drawn[(p, kind)] = Create(key, content.Patches[p], model, kind, reach && beyond == 0);
                return true;
            }
        }
        return true;
    }

    private (Rid, Rid) Create(TileKey key, Patch patch, PlantModel model, Kind kind, bool modelShadowsBeyond)
    {
        int count = patch.Ids.Length;
        bool card = kind == Kind.Card;
        int level = (int)kind - (3 - model.Levels.Length);
        var geometry = card ? _impostors.Quad : kind == Kind.Shadow ? model.Levels[^1].Mesh : model.Levels[level].Mesh;
        var material = card ? _impostors.Material : kind == Kind.Shadow ? model.Shadow : model.Levels[level].Material;
        var mesh = RenderingServer.MultimeshCreate();
        RenderingServer.MultimeshAllocateData(mesh, count, RenderingServer.MultimeshTransformFormat.Transform3D, customDataFormat: card);
        RenderingServer.MultimeshSetMesh(mesh, geometry.GetRid());
        RenderingServer.MultimeshSetBuffer(mesh, card ? CardBuffer(patch, model) : patch.Transforms);
        var instance = RenderingServer.InstanceCreate2(mesh, _scenario);
        RenderingServer.InstanceSetTransform(instance, Place(key));
        RenderingServer.InstanceGeometrySetMaterialOverride(instance, material.GetRid());
        bool detailed = GameSettings.TreeShadows.Index == 1 && GameSettings.Shadows.Index > 0, last = level == model.Levels.Length - 1;
        var cast = kind switch
        {
            // (with detailed shadows the levels the camera sees cast their own, and the stand-in is not there)
            Kind.Shadow => detailed ? RenderingServer.ShadowCastingSetting.Off : RenderingServer.ShadowCastingSetting.ShadowsOnly,
            Kind.Card => RenderingServer.ShadowCastingSetting.ShadowsOnly,
            _ => (last ? modelShadowsBeyond : detailed) ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off,
        };
        uint layer = Layer(kind);
        if ((_unshadowedLayers & layer) != 0 && cast != RenderingServer.ShadowCastingSetting.ShadowsOnly) cast = RenderingServer.ShadowCastingSetting.Off;
        RenderingServer.InstanceGeometrySetCastShadowsSetting(instance, cast);
        RenderingServer.InstanceSetLayerMask(instance, layer);
        RenderingServer.InstanceSetVisible(instance, Visible(kind) && !(kind == Kind.Shadow && detailed));
        return (mesh, instance);
    }

    /// <summary>The sun-facing shadow cards (D304), TreeImpostor.gdshader: species, card flag, and from which distance on.</summary>
    private static float[] CardBuffer(Patch patch, PlantModel model)
    {
        int count = patch.Ids.Length;
        var buffer = new float[count * 16];
        for (int i = 0; i < count; i++)
        {
            float scale = new Vector3(patch.Transforms[i * 12], patch.Transforms[i * 12 + 4], patch.Transforms[i * 12 + 8]).Length();
            Array.Copy(patch.Transforms, i * 12, buffer, i * 16, 12);
            // (the impostor is baked at the slot's height: the model's fit is in the picture already)
            foreach (int k in new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10 }) buffer[i * 16 + k] /= model.Fit;
            MultiMeshFill.Put(buffer, i * 16 + 12, new Color(patch.Species, 1, model.ShadowTo * scale, 0));
        }
        return buffer;
    }

    private static uint Layer(Kind kind) => kind is Kind.Level2 or Kind.Card ? RenderLayers.TreesFar : RenderLayers.TreesNear;
    private bool Visible(Kind kind) => (_hiddenLayers & Layer(kind)) == 0 && (kind is not (Kind.Shadow or Kind.Card) || (_unshadowedLayers & Layer(kind)) == 0);

    /// <summary>Benchmark ablations: leave kinds of trees, or their shadows, out (0, 0 = all back).</summary>
    public void Ablate(uint hiddenLayers, uint unshadowedLayers)
    {
        _hiddenLayers = hiddenLayers; _unshadowedLayers = unshadowedLayers;
        foreach (var cell in _cells.Values) Free(cell); // (created again within a few frames)
    }

    /// <summary>Batches, instances and triangles (if every instance were drawn) by kind (benchmark).</summary>
    public IEnumerable<(string Kind, long Nodes, long Instances, long Triangles, bool Shadow)> Count(Func<Mesh, long> triangles) =>
        _cells.Values.Where(c => c.Content != null).SelectMany(c => c.Drawn.Keys.Select(d => (d.Kind, c.Content!.Patches[d.Patch])))
            .GroupBy(d => d.Kind).Select(g => ($"plants_{g.Key.ToString().ToLowerInvariant()}", g.LongCount(), g.Sum(d => (long)d.Item2.Ids.Length),
                g.Sum(d => d.Item2.Ids.Length * triangles(MeshOf(_models[d.Item2.Species]!, g.Key))), g.Key is Kind.Shadow or Kind.Card));

    private Mesh MeshOf(PlantModel m, Kind kind) => kind == Kind.Card ? _impostors.Quad : kind == Kind.Shadow ? m.Levels[^1].Mesh : m.Levels[(int)kind - (3 - m.Levels.Length)].Mesh;

    // Cells come and go by distance along the ground; height only matters for the levels.
    private static (float Near, float Far) Flat(TileKey k, double x, double z)
    {
        double half = k.Size / 2, ax = Math.Abs(k.MinX + half - x), az = Math.Abs(k.MinZ + half - z);
        double nx = Math.Max(0, ax - half), nz = Math.Max(0, az - half), fx = ax + half, fz = az + half;
        return ((float)Math.Sqrt(nx * nx + nz * nz), (float)Math.Sqrt(fx * fx + fz * fz));
    }

    private static void Free((Rid Mesh, Rid Instance) rids)
    {
        RenderingServer.FreeRid(rids.Instance);
        RenderingServer.FreeRid(rids.Mesh);
    }

    private static void Free(Cell cell)
    {
        foreach (var rids in cell.Drawn.Values) Free(rids);
        cell.Drawn.Clear();
    }

    public void Dispose()
    {
        foreach (var cell in _cells.Values) Free(cell);
        _cells.Clear();
        Trees = 0;
    }
}
