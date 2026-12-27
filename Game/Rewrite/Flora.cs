using System;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>One plant (tile-local transform, 1 m scaled to the plant's size).</summary>
public readonly record struct FloraInstance(int Species, Transform3D Transform, Color Tint);

/// <summary>
/// The small plants of meadows, shores and waters: names and heights. CoverPlants.cs draws them.
/// Where they grow: GroundCover.Flora (vegetation as populations, docs/design-inbox/NOOR_VEGETATION_POPULATIONS.md).
/// </summary>
public static class Flora
{
    public enum Form { Upright, Floating, Underwater }

    /// <summary>A sprite: file, height range in metres, how it is drawn, how much it sways.</summary>
    public readonly record struct Species(string File, float MinHeight, float MaxHeight, Form Form);

    // Indices into All (= texture array layers).
    public const int ShortA = 0, ShortB = 1, MediumA = 2, MediumB = 3, TallA = 4, TallB = 5, TallC = 6, TallD = 7, Lush = 8,
        Seeded = 9, WheatYoung = 10, WheatGolden = 11,
        ReedsCommon = 12, ReedsRush = 13, Cattails = 14, Flowering = 15,
        LilyPads = 16, WaterLilies = 17, Duckweed = 18,
        Submerged = 19, Seagrass = 20, EelgrassTall = 21, Broadleaf = 22, Feathery = 23, Mixed = 24, GreenAlgae = 25, RedAlgae = 26, Kelp = 27;

    public static readonly Species[] All =
    {
        new("grass_short_a", .45f, .7f, Form.Upright), new("grass_short_b", .45f, .7f, Form.Upright),
        new("grass_medium_a", .6f, .9f, Form.Upright), new("grass_medium_b", .6f, .9f, Form.Upright),
        new("grass_tall_a", .8f, 1.15f, Form.Upright), new("grass_tall_b", .8f, 1.15f, Form.Upright),
        new("grass_tall_c", .85f, 1.2f, Form.Upright), new("grass_tall_d", .85f, 1.25f, Form.Upright),
        new("grass_lush", .7f, 1.05f, Form.Upright), new("grass_seeded", .9f, 1.25f, Form.Upright),
        new("wheat_young", .9f, 1.2f, Form.Upright), new("wheat_golden", .95f, 1.25f, Form.Upright),
        new("reeds_common", 1.9f, 2.6f, Form.Upright), new("reeds_rush", 1.3f, 1.8f, Form.Upright),
        new("cattails", 1.7f, 2.3f, Form.Upright), new("flowering_aquatic", .7f, 1.05f, Form.Upright),
        new("lily_pads", 1f, 1.8f, Form.Floating), new("water_lilies", 1f, 1.6f, Form.Floating), new("duckweed", 1.2f, 2.2f, Form.Floating),
        new("submerged_plant", .5f, 1.1f, Form.Underwater), new("seagrass", .5f, .9f, Form.Underwater),
        new("eelgrass_tall", .8f, 1.6f, Form.Underwater), new("broadleaf_aquatic", .6f, 1.1f, Form.Underwater),
        new("feathery_aquatic", .6f, 1.2f, Form.Underwater), new("mixed_aquatic", .6f, 1.1f, Form.Underwater),
        new("green_algae", .4f, .8f, Form.Underwater), new("red_algae", .5f, 1f, Form.Underwater), new("kelp", 2.5f, 5.5f, Form.Underwater),
    };

}
