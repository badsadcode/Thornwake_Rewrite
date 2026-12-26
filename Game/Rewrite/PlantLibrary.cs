using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>One level of a tree: shown between two distances (m, for a tree at scale 1).</summary>
public sealed record PlantLevel(Mesh Mesh, ShaderMaterial Material, float From, float To);

/// <summary>A tree of the plant library standing in for a slot of <see cref="Vegetation.Species"/>.</summary>
/// <param name="Fit">Scale that brings the model to the slot's height (a tree's own scale comes on top).</param>
/// <param name="Shadow">The light model at any distance: casts the shadow of whatever level the camera sees.</param>
/// <param name="Alone">Material per level without hand-overs, for a tree drawn on its own.</param>
public sealed record PlantModel(string Name, float Fit, float Height, float Width, PlantLevel[] Levels, ShaderMaterial Shadow, ShaderMaterial[] Alone)
{
    /// <summary>Where the last level but one ends (scale 1): shadow models end there, sun-facing cards begin.</summary>
    public float ShadowTo => Levels[^2].To;
}

/// <summary>
/// The plant library (docs/VEGETATION_MIGRATION.md): trees exported by BadVeggies (Assets/Plants, one .glb per level) for
/// the game's tree slots, listed in Assets/Plants/plant_map.json. Every level is one mesh with one material: one draw per
/// species, level and cell. Switch distances come from the files ("maxDistance" on the node: where the next level looks
/// the same), times the setting *Full-detail trees* over its default.
/// </summary>
public static class PlantLibrary
{
    public const string Folder = "res://Assets/Plants/";
    private static Dictionary<string, (string Plant, float Height)>? _map;
    private static readonly Dictionary<int, PlantModel?> Models = new();
    private static readonly Dictionary<ulong, Texture2D> Textures = new();
    private static float _stretch = -1;

    /// <summary>The trees are drawn from this library now (setting *Tree models → plant library*).</summary>
    public static bool Active => GameSettings.TreeModels.Index == 3;

    /// <summary>The model for a tree slot; null when the library has none (the slot keeps its earlier model). Main thread.</summary>
    public static PlantModel? Model(int species)
    {
        float stretch = GameSettings.TreeFullDetail.F / (float)GameSettings.TreeFullDetail.Default;
        if (stretch != _stretch) { _stretch = stretch; Models.Clear(); }
        if (Models.TryGetValue(species, out var model)) return model;
        return Models[species] = Map().TryGetValue(Vegetation.Species[species], out var entry) ? Load(entry.Plant, entry.Height, stretch) : null;
    }

    /// <summary>Free the cached resources (scene exit).</summary>
    public static void Release() { Models.Clear(); Textures.Clear(); PlantPieces.Release(); }

    private static Dictionary<string, (string Plant, float Height)> Map()
    {
        if (_map != null) return _map;
        _map = new();
        using var file = FileAccess.Open(Folder + "plant_map.json", FileAccess.ModeFlags.Read);
        if (file == null) { GD.PushWarning("Plant library: plant_map.json missing"); return _map; }
        using var doc = JsonDocument.Parse(file.GetAsText());
        foreach (var slot in doc.RootElement.EnumerateObject())
            _map[slot.Name] = (slot.Value.GetProperty("plant").GetString()!, (float)slot.Value.GetProperty("height").GetDouble());
        return _map;
    }

    private static PlantModel? Load(string name, float height, float stretch)
    {
        var loaded = new List<(Mesh Mesh, float To)>();
        for (int l = 0; l < 3; l++)
        {
            string path = $"{Folder}{name}_LOD{l}.glb";
            if (!ResourceLoader.Exists(path)) break;
            var root = GD.Load<PackedScene>(path).Instantiate();
            var node = MeshNodes(root).First();
            loaded.Add((node.Mesh, Extra(node, "maxDistance", 0)));
            root.Free();
        }
        if (loaded.Count < 2) { GD.PushWarning($"Plant library: {name} is missing or has fewer than two levels"); return null; }
        var box = loaded[0].Mesh.GetAabb();
        var levels = new PlantLevel[loaded.Count];
        float from = 0;
        for (int l = 0; l < levels.Length; l++)
        {
            // The last level goes on to the impostors, wherever the settings put those.
            float to = l == levels.Length - 1 || loaded[l].To <= 0 ? 1e6f : loaded[l].To * stretch;
            levels[l] = new PlantLevel(loaded[l].Mesh, Material(loaded[l].Mesh, from, to), from, to);
            from = to;
        }
        var last = levels[^1].Mesh;
        return new PlantModel(name, height / box.End.Y, box.End.Y, Math.Max(box.Size.X, box.Size.Z), levels,
            Material(last, 0, levels[^2].To), levels.Select(l => Material(l.Mesh, 0, 1e6f)).ToArray());
    }

    public static ShaderMaterial Material(Mesh mesh, float from, float to, string shader = "res://Game/Rewrite/TreePlant.gdshader")
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        if (mesh.SurfaceGetMaterial(0) is BaseMaterial3D { AlbedoTexture: { } texture }) material.SetShaderParameter("pixel_map", Shared(texture));
        material.SetShaderParameter("vertex_tint", true);
        if (shader.EndsWith("/TreePlant.gdshader")) { material.SetShaderParameter("shown_from", from); material.SetShaderParameter("shown_to", to); }
        return material;
    }

    /// <summary>Most lighter levels carry the same picture, across species too: keep one of each.</summary>
    private static Texture2D Shared(Texture2D texture)
    {
        if (DisplayServer.GetName() == "headless" || texture.GetImage() is not { } image) return texture;
        ulong hash = 14695981039346656037UL;
        foreach (byte b in image.GetData()) hash = (hash ^ b) * 1099511628211UL;
        return Textures.TryGetValue(hash, out var known) ? known : Textures[hash] = texture;
    }

    public static IEnumerable<MeshInstance3D> MeshNodes(Node node)
    {
        if (node is MeshInstance3D m) yield return m;
        foreach (var child in node.GetChildren()) foreach (var found in MeshNodes(child)) yield return found;
    }

    /// <summary>A number from a glTF node's "extras".</summary>
    public static float Extra(Node node, string key, float missing) =>
        node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary().TryGetValue(key, out var v) ? v.AsSingle() : missing;
}
