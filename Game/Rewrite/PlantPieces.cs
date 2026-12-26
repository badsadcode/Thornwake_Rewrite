using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// What a tree of the plant library falls apart into (docs/VEGETATION_MIGRATION.md): <c>&lt;name&gt;_Chopped.glb</c> holds its
/// stump and top (together the standing tree) and the logs of its trunk. Loaded the first time a tree of the kind is
/// chopped; standing trees cost nothing. Only the picture: hits, the fall, the trunk and the logs are GameRules' and
/// WorldLab.Felling's as before.
/// </summary>
public sealed class PlantPieces
{
    public sealed record Piece(Mesh Mesh, Transform3D Place, float Length, float Radius);

    private static readonly Dictionary<int, PlantPieces?> Known = new();

    /// <summary>Middle of the cut, tree space at scale 1 (metres of the model, before <see cref="Fit"/>).</summary>
    public required Vector3 Cut { get; init; }
    public required float Fit { get; init; }
    public required float CrownRadius { get; init; }
    public required Piece Stump { get; init; }
    public required Piece Top { get; init; }
    public required Piece[] Logs { get; init; }
    public float TrunkRadius => Logs[0].Radius;

    /// <summary>The pieces for a tree slot; null when its trees are not from the library (or have no pieces).</summary>
    public static PlantPieces? Of(int species)
    {
        if (!PlantLibrary.Active || species < 0 || species >= Vegetation.Species.Length || PlantLibrary.Model(species) is not { } model) return null;
        if (Known.TryGetValue(species, out var known)) return known;
        string path = $"{PlantLibrary.Folder}{model.Name}_Chopped.glb";
        if (!ResourceLoader.Exists(path)) return Known[species] = null;
        var root = GD.Load<PackedScene>(path).Instantiate();
        var nodes = PlantLibrary.MeshNodes(root).ToDictionary(n => n.Name.ToString());
        PlantPieces? pieces = null;
        if (nodes.TryGetValue("Stump", out var stump) && nodes.TryGetValue("Top", out var top) && nodes.ContainsKey("Log1"))
            pieces = new PlantPieces
            {
                Cut = new Vector3(PlantLibrary.Extra(stump, "cutX", 0), PlantLibrary.Extra(stump, "cutHeight", .5f), PlantLibrary.Extra(stump, "cutZ", 0)),
                Fit = model.Fit, CrownRadius = model.Width / 2, Stump = At(stump), Top = At(top),
                Logs = nodes.Where(n => n.Key.StartsWith("Log")).OrderBy(n => n.Value.Position.Y).Select(n => At(n.Value)).ToArray(),
            };
        root.Free();
        return Known[species] = pieces;

        static Piece At(MeshInstance3D n) => new(n.Mesh, n.Transform, PlantLibrary.Extra(n, "length", 1), PlantLibrary.Extra(n, "radius", .2f));
    }

    public static void Release() => Known.Clear();

    private ShaderMaterial Material(Piece piece, bool standing)
    {
        var m = PlantLibrary.Material(piece.Mesh, 0, 0, "res://Game/Rewrite/TreePlantPiece.gdshader");
        m.SetShaderParameter("place", new Projection(piece.Place));
        m.SetShaderParameter("cut", Cut);
        m.SetShaderParameter("standing", standing ? 1f : 0f);
        return m;
    }

    private static MeshInstance3D Show(Piece piece, ShaderMaterial material) =>
        new() { Mesh = piece.Mesh, MaterialOverride = material, Layers = RenderLayers.TreesNear, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };

    /// <summary>The stump a felled tree leaves; its origin is the tree's base.</summary>
    public Node3D StumpNode(float scale, float yaw)
    {
        var root = new Node3D { Name = "Stump", Rotation = new Vector3(0, yaw, 0) };
        var mesh = Show(Stump, Material(Stump, false));
        mesh.Transform = new Transform3D(Basis.FromScale(Vector3.One * scale * Fit), Vector3.Zero) * Stump.Place;
        root.AddChild(mesh);
        return root;
    }

    /// <summary>The bare trunk as the rules have it (length and radius theirs), made of the model's logs end to end along Y.</summary>
    public Node3D TrunkNode(float length, float radius)
    {
        var root = new Node3D { Name = "Trunk" };
        float total = Logs.Sum(l => l.Length), stretch = length / total, thick = radius / TrunkRadius, at = -length / 2;
        foreach (var log in Logs)
        {
            float long_ = log.Length * stretch;
            var mesh = Show(log, Material(log, false));
            mesh.Transform = new Transform3D(Basis.FromScale(new Vector3(thick, stretch, thick)), new Vector3(0, at + long_ / 2, 0));
            root.AddChild(mesh);
            at += long_;
        }
        return root;
    }

    public Felling Fell(Node3D pivot, float scale, float yaw) => new(this, pivot, scale, yaw);

    /// <summary>A tree being chopped, tipping over and coming down, under a pivot at its base.</summary>
    public sealed class Felling
    {
        private readonly PlantPieces _p;
        private readonly MeshInstance3D _stump, _top;
        private readonly ShaderMaterial _stumpLook, _topLook;
        private readonly Transform3D _standing;     // the tree under the pivot: turn and scale
        private readonly Vector3 _cut;              // under the pivot
        private readonly float _yaw, _scale;
        private Vector3 _sag, _sagSpeed;
        private double _down = -1;

        public Felling(PlantPieces p, Node3D pivot, float scale, float yaw)
        {
            _p = p; _yaw = yaw; _scale = scale * p.Fit;
            _standing = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * _scale), Vector3.Zero);
            _cut = _standing * p.Cut;
            _stumpLook = p.Material(p.Stump, true); _topLook = p.Material(p.Top, true);
            _topLook.SetShaderParameter("crown", p.CrownRadius);
            // (the tree's own shade, as tree_variation in TreeFade.gdshaderinc)
            float v = Mathf.PosMod(_standing.Basis.X.X / _standing.Basis.X.Length() * 47.13f, 1) - .5f;
            var shade = new Vector3(1 + v * .45f, 1 + v * .22f, 1 - v * .1f);
            _topLook.SetShaderParameter("variation", shade); _stumpLook.SetShaderParameter("variation", shade);
            _stump = Show(p.Stump, _stumpLook); _top = Show(p.Top, _topLook);
            _stump.Transform = _standing * p.Stump.Place; _top.Transform = _standing * p.Top.Place;
            pivot.AddChild(_stump); pivot.AddChild(_top);
        }

        /// <summary>The wedge on the side it will fall to; past 60 % the cut from behind.</summary>
        public void Notch(Vector3 towards, float progress)
        {
            var d = new Basis(Vector3.Up, -_yaw) * towards;
            float open = Math.Clamp(progress / .6f, .15f, 1), back = Math.Clamp((progress - .6f) / .4f, 0, 1);
            var notch = new Vector4(d.X, d.Z, _p.TrunkRadius * (.75f + .5f * open), _p.TrunkRadius * .45f * open);
            foreach (var look in new[] { _stumpLook, _topLook }) { look.SetShaderParameter("notch", notch); look.SetShaderParameter("back_cut", back); }
        }

        /// <summary>Lean or fall about the cut: the stump stays (hidden once the rules' own stump stands there).</summary>
        public void Tip(Basis turn, bool stumpToo)
        {
            _top.Transform = new Transform3D(turn, _cut - turn * _cut) * _standing * _p.Top.Place;
            _stump.Visible = stumpToo;
        }

        /// <summary>The crown lags behind the trunk and swings through when that stops; near the end it lies on the ground.</summary>
        /// <param name="speed">World velocity of the crown's middle.</param>
        /// <param name="ground">Plane of the ground where it lands (scene space: normal, distance).</param>
        public void Bend(Vector3 speed, Vector4 ground, float lying, float dt)
        {
            var target = (-speed * .07f).LimitLength(_p.CrownRadius * _scale * .35f);
            for (int i = 0; i < 2; i++) // (stiff spring: two steps a frame)
            {
                _sagSpeed += ((target - _sag) * 70 - _sagSpeed * 5) * dt / 2;
                _sag += _sagSpeed * dt / 2;
            }
            _topLook.SetShaderParameter("sag", _sag);
            _topLook.SetShaderParameter("ground", ground);
            _topLook.SetShaderParameter("lying", lying);
            _topLook.SetShaderParameter("standing", 1 - lying);
        }

        /// <summary>After it hit the ground: the wood is the rules' trunk now; the leaves settle and are gone in about two seconds.</summary>
        /// <returns>False once nothing is left to see.</returns>
        public bool Settle(double delta)
        {
            if (_down < 0) { _down = 0; _stump.Visible = false; _topLook.SetShaderParameter("bare", 1f); }
            _down += delta;
            _topLook.SetShaderParameter("dissolve", (float)Math.Clamp((_down - .3) / 1.6, 0, 1));
            return _down < 1.9;
        }
    }
}
