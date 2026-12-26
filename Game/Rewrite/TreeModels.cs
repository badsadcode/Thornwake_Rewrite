using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
using Thornwake.World;

namespace Thornwake.Rewrite;

/// <summary>
/// Tree models (D303): which models draw the game's tree slots (<see cref="Vegetation.Species"/>). With *Tree models →
/// species pack* each slot listed in Assets/Trees/species_map.json is drawn with one of Tom's Light-pack trees instead of
/// the woodland pack's model or the placeholder plant; scaled to the slot's earlier height, or at the species' real height.
/// Placement, felling, collision and everything else stay the slot's own.
/// </summary>
public static class TreeModels
{
    private const string Folder = "res://Assets/Trees/";
    private static Dictionary<string, (string File, float TodayScale)>? _map;

    /// <summary>Fills <see cref="WoodlandAssets.Replacements"/> from the setting (before the tree catalogue is built).</summary>
    public static void Apply()
    {
        WoodlandAssets.Replacements.Clear();
        int mode = GameSettings.TreeModels.Index;
        if (mode is 0 or 3) return; // (3: the plant library, PlantLibrary.cs)
        foreach (var (slot, (file, today)) in Map())
            WoodlandAssets.Replacements[slot] = (Folder + file, mode == 1 ? today : 1f);
    }

    /// <summary>Whether this slot is drawn from the species pack now.</summary>
    public static bool Replaced(string slot) => WoodlandAssets.Replacements.ContainsKey(slot);

    private static Dictionary<string, (string, float)> Map()
    {
        if (_map != null) return _map;
        _map = new();
        using var file = FileAccess.Open(Folder + "species_map.json", FileAccess.ModeFlags.Read);
        if (file == null) { GD.PushWarning("Tree models: species_map.json missing"); return _map; }
        using var doc = JsonDocument.Parse(file.GetAsText());
        foreach (var slot in doc.RootElement.EnumerateObject())
            _map[slot.Name] = (slot.Value.GetProperty("file").GetString()!, (float)slot.Value.GetProperty("today_scale").GetDouble());
        return _map;
    }
}
