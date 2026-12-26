using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Thornwake.Hydraulics;
using Thornwake.WorldGen;

namespace Thornwake.Rewrite;

/// <summary>
/// Runs the <see cref="LocalWater"/> simulation around the player and draws it: one mesh per 16 m chunk with a vertex
/// at every 0.5 m cell, rebuilt only when its water changed visibly (a few chunks per frame). Uses the terrain water
/// material, so simulated water looks like the rivers (flow ripples from the simulated velocity).
/// </summary>
public partial class LocalWaterView : Node3D
{
    public LocalWater? Sim { get; private set; }
    private ShaderMaterial _material = null!;
    private TerrainSampler? _sampler;
    private double _originX, _originZ;
    private readonly Dictionary<(long, long), Node3D> _meshes = new();
    private ShaderMaterial _wetMaterial = null!;
    // Chunks waiting for a mesh rebuild, oldest first (a set alone kept serving the same busy chunks and starved the rest).
    private readonly HashSet<(long, long)> _pending = new();
    private readonly Queue<(long, long)> _order = new();
    private const int N = LocalWater.ChunkCells + 1;
    private readonly float[] _floor = new float[N * N], _depth = new float[N * N], _vx = new float[N * N], _vz = new float[N * N], _wet = new float[N * N], _join = new float[N * N];

    public void Configure(TerrainSampler sampler, ShaderMaterial material, double originX, double originZ)
    {
        foreach (var mesh in _meshes.Values) mesh.QueueFree();
        _meshes.Clear(); _pending.Clear(); _order.Clear();
        _moving = null;
        _material = material; _originX = originX; _originZ = originZ; _sampler = sampler;
        // Drawn before the water (both are transparent passes), so the film never multiplies over a water surface.
        _wetMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Rewrite/WetGround.gdshader"), RenderPriority = -1 };
        Sim = new LocalWater((cx, cz) => LocalWater.FromSampler(sampler, cx, cz));
    }

    public void Rebase(double originX, double originZ)
    {
        _originX = originX; _originZ = originZ;
        foreach (var ((cx, cz), mesh) in _meshes) mesh.Position = ChunkPosition(cx, cz);
    }

    private Vector3 ChunkPosition(long cx, long cz) =>
        new((float)(cx * LocalWater.ChunkSize - _originX), 0, (float)(cz * LocalWater.ChunkSize - _originZ));

    /// <summary>Physics tick: follow the player and advance the water (two half steps keep deep water stable).</summary>
    public void Step(float dt, double playerX, double playerZ)
    {
        if (Sim == null || !GameSettings.WaterSimulation.On) return;
        FollowPlayer(playerX, playerZ);
        if (!Sim.Placed) return;
        Sim.Step(dt * .5f); Sim.Step(dt * .5f);
        foreach (var chunk in Sim.TakeDirty()) if (_pending.Add(chunk)) _order.Enqueue(chunk);
    }

    private Task<Dictionary<(long, long), ChunkGround>>? _moving;
    private long _moveX, _moveZ, _moveEdits;

    /// <summary>
    /// The simulated window follows the player with its new ground sampled on a worker thread: on the main thread this
    /// froze the game for ~100 ms every time the player crossed two chunks (D311). It arrives a few frames later; the
    /// window reaches four chunks past the player, so that is not seen.
    /// </summary>
    private void FollowPlayer(double x, double z)
    {
        if (_moving is { IsCompleted: true } done)
        {
            _moving = null;
            // (dug while it was sampling: that ground may be old, so sample it again here)
            Sim!.MoveTo(_moveX, _moveZ, done.IsCompletedSuccessfully && _moveEdits == _sampler!.Edits.Version ? done.Result : null);
        }
        if (_moving != null || !Sim!.WantsMove(x, z, out _moveX, out _moveZ)) return;
        var chunks = Sim.MissingChunks(_moveX, _moveZ);
        var sampler = _sampler!;
        _moveEdits = sampler.Edits.Version;
        _moving = Background.Run(() =>
        {
            var ground = new ConcurrentDictionary<(long, long), ChunkGround>();
            Parallel.ForEach(chunks, new ParallelOptions { MaxDegreeOfParallelism = 3 }, c => ground[c] = LocalWater.FromSampler(sampler, c.X, c.Z));
            return new Dictionary<(long, long), ChunkGround>(ground);
        });
    }

    public override void _Process(double delta)
    {
        if (Sim == null) return;
        for (int budget = 10; budget > 0 && _order.Count > 0; budget--)
        {
            var chunk = _order.Dequeue();
            _pending.Remove(chunk);
            Rebuild(chunk.Item1, chunk.Item2);
        }
    }

    private void Rebuild(long cx, long cz)
    {
        // Water left behind outside the simulated area (a filled trench, a pond) stays drawn as it was.
        if (Sim != null && !Sim.InWindow(cx, cz) && Sim.HasDormant(cx, cz)) return;
        _meshes.Remove((cx, cz), out var old);
        old?.QueueFree();
        if (Sim == null || !Sim.ChunkView(cx, cz, _floor, _depth, _vx, _vz, _wet, _join)) return;
        // Biome water tint like the generated water (it went missing in dug holes): the chunk's four corners,
        // interpolated (a tint varies over kilometres).
        Vector2 t00 = Vector2.Zero, t10 = Vector2.Zero, t01 = Vector2.Zero, t11 = Vector2.Zero;
        if (_sampler != null)
        {
            double x0 = cx * LocalWater.ChunkSize, z0 = cz * LocalWater.ChunkSize, size = LocalWater.ChunkSize;
            t00 = TileBuilder.WaterTintAt(_sampler, x0, z0); t10 = TileBuilder.WaterTintAt(_sampler, x0 + size, z0);
            t01 = TileBuilder.WaterTintAt(_sampler, x0, z0 + size); t11 = TileBuilder.WaterTintAt(_sampler, x0 + size, z0 + size);
        }
        var tint = new Vector2[N * N];
        var root = new Node3D { Position = ChunkPosition(cx, cz) };
        var wetMesh = WetMesh();
        if (wetMesh != null) root.AddChild(new MeshInstance3D { Mesh = wetMesh, MaterialOverride = _wetMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        const float Wet = .008f;
        var vertices = new Vector3[N * N]; var colors = new Color[N * N]; var flow = new Vector2[N * N]; var normals = new Vector3[N * N];
        bool any = false;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int k = j * N + i;
                float y;
                if (_depth[k] > Wet) { y = _floor[k] + _depth[k] + .01f; any = true; }
                else
                {
                    // Dry vertex beside water: the neighbours' surface, so the sheet ends at the true shoreline.
                    float sum = 0; int count = 0;
                    for (int b = -1; b <= 1; b++)
                        for (int a = -1; a <= 1; a++)
                        {
                            int x = i + a, z = j + b;
                            if (x < 0 || z < 0 || x >= N || z >= N || _depth[z * N + x] <= Wet) continue;
                            sum += _floor[z * N + x] + _depth[z * N + x]; count++;
                        }
                    y = count > 0 ? Math.Min(sum / count, _floor[k] + .01f) : _floor[k] - .3f;
                }
                vertices[k] = new Vector3((i + .5f) * (float)LocalWater.Cell, y, (j + .5f) * (float)LocalWater.Cell);
                normals[k] = Vector3.Up;
                // Fast sheets read as rivers, still pools as lakes.
                float speed = MathF.Sqrt(_vx[k] * _vx[k] + _vz[k] * _vz[k]);
                // Drawn as river water (no lake waves on puddles); alpha = edge fade: overlap with the terrain's river or
                // lake sheet fades out away from the simulated water.
                colors[k] = new Color(Math.Clamp(_depth[k] / 20, 0, 1), TileBuilder.RiverCode, 0, _join[k]);
                tint[k] = Tint((float)i / (N - 1), (float)j / (N - 1));
                flow[k] = new Vector2(_vx[k], _vz[k]);
            }
        if (!any) { Keep(); return; }
        var indices = new List<int>();
        for (int j = 0; j < N - 1; j++)
            for (int i = 0; i < N - 1; i++)
            {
                int a = j * N + i, b = a + 1, c = a + N, d = c + 1;
                if (_depth[a] <= Wet && _depth[b] <= Wet && _depth[c] <= Wet && _depth[d] <= Wet) continue;
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(b); indices.Add(d); indices.Add(c);
            }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = flow;
        arrays[(int)Mesh.ArrayType.TexUV2] = tint;
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Keep();

        // Packed colours cannot be blended: the dominant corner's colour, the strength interpolated.
        Vector2 Tint(float u, float v)
        {
            float w00 = (1 - u) * (1 - v), w10 = u * (1 - v), w01 = (1 - u) * v, w11 = u * v;
            float strength = t00.Y * w00 + t10.Y * w10 + t01.Y * w01 + t11.Y * w11;
            var best = w00 >= w10 && w00 >= w01 && w00 >= w11 ? t00 : w10 >= w01 && w10 >= w11 ? t10 : w01 >= w11 ? t01 : t11;
            if (best.Y <= 0) best = t00.Y > 0 ? t00 : t10.Y > 0 ? t10 : t01.Y > 0 ? t01 : t11;
            return new Vector2(best.X, strength);
        }

        void Keep()
        {
            if (root.GetChildCount() == 0) { root.Free(); return; }
            AddChild(root);
            _meshes[(cx, cz)] = root;
        }
    }

    /// <summary>Darkened film over wet ground (cells that held water recently), 3 cm above the floor.</summary>
    private ArrayMesh? WetMesh()
    {
        var indices = new List<int>();
        for (int j = 0; j < N - 1; j++)
            for (int i = 0; i < N - 1; i++)
            {
                int a = j * N + i, b = a + 1, c = a + N, d = c + 1;
                if (_wet[a] <= 0 && _wet[b] <= 0 && _wet[c] <= 0 && _wet[d] <= 0) continue;
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(b); indices.Add(d); indices.Add(c);
            }
        if (indices.Count == 0) return null;
        var vertices = new Vector3[N * N]; var colors = new Color[N * N];
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int k = j * N + i;
                vertices[k] = new Vector3((i + .5f) * (float)LocalWater.Cell, _floor[k] + .03f, (j + .5f) * (float)LocalWater.Cell);
                // Only where the ground is wet but uncovered: under water the water itself shows the bed.
                colors[k] = new Color(1, 1, 1, _depth[k] > .008f ? 0 : _wet[k]);
            }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public void Clear() { Sim?.Clear(); }
}
