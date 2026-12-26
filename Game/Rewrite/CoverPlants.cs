using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// *Grass and plants → Salt &amp; Timber*: the plant populations of GroundCover.Flora drawn as that game's little plant models
/// (Assets/Plants/Cover, exported by BadVeggies) instead of the pixel-art sprites. Where what grows stays the populations';
/// only the picture changes, with a flower or a fern now and then among the grass.
/// </summary>
public static class CoverPlants
{
    public static bool Active => GameSettings.GrassStyle.Index == 2;

    private sealed record Level(Mesh Mesh, ShaderMaterial Material, float From, float To);
    /// <param name="Fit">Scale that makes the model 1 m tall (floating leaves: 1 m wide), as the sprites are.</param>
    private sealed record Plant(Level[] Levels, float Fit);

    // One name per Flora index; share of the ground's tint.
    private static readonly string[] Names =
    {
        "grass", "grass", "grass", "grass", "grass", "grass", "grass", "grass", "grass", "savanna_grass", "savanna_grass", "wheat",
        "reeds", "bulrush", "cattail", "yellow_iris", "water_lily", "pink_lily", "duckweed",
        "pondweed", "seagrass", "eelgrass", "tape_grass", "milfoil", "crowfoot", "sea_lettuce", "red_algae", "kelp",
    };
    private static readonly string[] Flowers = { "daisy", "daisy", "cornflower", "poppy" };
    private static readonly Dictionary<(string, int), Plant?> Known = new();

    /// <summary>How much nearer than in the files (made for close looks) the lighter levels take over; grass is dense here.</summary>
    private const float Stretch = 1.6f;

    /// <summary>These tufts are about twice as wide as the sprites the populations are counted for: half of them cover the
    /// same ground (measured, D309: all of them cost 5 ms in a dense forest).</summary>
    private const float GrassShare = .5f;
    /// <summary>Share of the grass distance the tufts go to: past it the ground's own grass (same colours) carries on.</summary>
    private const float Range = .4f;

    /// <summary>The plant drawn for an instance; null for the tufts left out.</summary>
    private static string? NameOf(FloraInstance f)
    {
        if (f.Species > Flora.Seeded) return Names[f.Species];
        var o = f.Transform.Origin;
        float pick = Mathf.PosMod(o.X * 12.9898f + o.Z * 78.233f, 1);
        if (Mathf.PosMod(o.X * 39.346f + o.Z * 11.135f, 1) > GrassShare) return null;
        // (short and medium grass carries the meadow's flowers, lush patches ferns)
        if (f.Species == Flora.Lush && pick < .35f) return "fern";
        if (f.Species <= Flora.MediumB && pick < .05f) return Flowers[(int)(pick * 80)];
        return Names[f.Species];
    }

    /// <summary>Adds the batches of one kind of plants to a tile, in 32 m squares: a square is drawn only at the levels some
    /// plant in it needs.</summary>
    public static void AddTo(Node3D root, FloraInstance[] items, int motion, float visibleTo, GeometryInstance3D.ShadowCastingSetting shadows)
    {
        if (motion == 1) visibleTo = Math.Max(60, visibleTo * Range);
        foreach (var group in items.GroupBy(f => (Name: NameOf(f), X: (int)Math.Floor(f.Transform.Origin.X / 32), Z: (int)Math.Floor(f.Transform.Origin.Z / 32))))
        {
            if (group.Key.Name == null || Get(group.Key.Name, motion) is not { } plant) continue;
            var some = group.ToArray();
            var centre = Vector3.Zero;
            foreach (var f in some) centre += f.Transform.Origin;
            centre /= some.Length;
            float reach = 0, largest = 0;
            foreach (var f in some)
            {
                reach = Math.Max(reach, f.Transform.Origin.DistanceTo(centre));
                largest = Math.Max(largest, f.Transform.Basis.Y.Length() * plant.Fit);
            }
            for (int l = 0; l < plant.Levels.Length; l++)
            {
                var level = plant.Levels[l];
                float begin = level.From * largest * .6f - reach - 2, end = Math.Min(visibleTo, level.To * largest) + reach + 2;
                if (level.From * largest * .6f > visibleTo) continue;
                var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = level.Mesh };
                MultiMeshFill.Fill(multi, some.Length, i => new Transform3D(some[i].Transform.Basis.Scaled(Vector3.One * plant.Fit), some[i].Transform.Origin - centre), custom: i => some[i].Tint);
                level.Material.SetShaderParameter("vanish", visibleTo);
                root.AddChild(new MultiMeshInstance3D
                {
                    Multimesh = multi, MaterialOverride = level.Material, Position = centre, Layers = RenderLayers.Plants,
                    CastShadow = l < 2 ? shadows : GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeBegin = Math.Max(0, begin), VisibilityRangeEnd = end,
                });
            }
        }
    }

    private static Plant? Get(string name, int motion)
    {
        if (Known.TryGetValue((name, motion), out var known)) return known;
        var levels = new List<Level>();
        float fit = 1, from = 0;
        for (int l = 0; l < 3; l++)
        {
            string path = $"{PlantLibrary.Folder}Cover/{name}_LOD{l}.glb";
            if (!ResourceLoader.Exists(path)) break;
            var scene = GD.Load<PackedScene>(path).Instantiate();
            var node = PlantLibrary.MeshNodes(scene).First();
            var size = node.Mesh.GetAabb();
            if (l == 0) fit = 1 / (motion == 0 ? Math.Max(size.Size.X, size.Size.Z) : Math.Max(size.End.Y, .05f));
            float to = PlantLibrary.Extra(node, "maxDistance", 0) * Stretch;
            var material = PlantLibrary.Material(node.Mesh, 0, 0, "res://Game/Rewrite/CoverPlant.gdshader");
            bool last = l == 2 || to <= 0 || !ResourceLoader.Exists($"{PlantLibrary.Folder}Cover/{name}_LOD{l + 1}.glb");
            if (last) to = 1e6f;
            material.SetShaderParameter("shown_from", from);
            material.SetShaderParameter("shown_to", to);
            material.SetShaderParameter("motion", (float)motion);
            material.SetShaderParameter("tint_share", motion == 1 && name is "grass" or "savanna_grass" ? .7f : name == "fern" ? .35f : 0f);
            levels.Add(new Level(node.Mesh, material, from, to));
            scene.Free();
            from = to;
            if (last) break;
        }
        return Known[(name, motion)] = levels.Count > 0 ? new Plant(levels.ToArray(), fit) : null;
    }

    public static void Release() => Known.Clear();
}
