using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// One tweakable number: a slider (Step &gt; 0), a checkbox (Options == null, range 0..1, step 1) or a choice
/// (Options != null, value = option index). Values are doubles so every kind shares one store and one UI builder.
/// Reads are plain field reads (safe from tile-builder worker threads; a change only takes effect on the next build).
/// </summary>
public sealed class Setting
{
    public string Key { get; }
    public string Section { get; }
    public string Label { get; }
    public string Tip { get; }
    public double Min { get; }
    public double Max { get; }
    public double Step { get; }
    public double Default { get; set; }
    public string[]? Options { get; }
    public string Unit { get; }
    /// <summary>Changing it needs the terrain tiles rebuilt (scatter density, view distances).</summary>
    public bool Rebuild { get; }
    /// <summary>Value shown as "auto" (the world recipe decides).</summary>
    public double? AutoAt { get; init; }
    /// <summary>Optional word shown after the number (e.g. the sea state's calm / breezy / rough / storm).</summary>
    public Func<double, string>? Describe { get; init; }
    public bool IsToggle => Options == null && Min == 0 && Max == 1 && Step == 1;
    private double _value;

    public Setting(string key, string section, string label, double min, double max, double step, double @default, string tip,
        string unit = "", string[]? options = null, bool rebuild = false)
    {
        Key = key; Section = section; Label = label; Min = min; Max = max; Step = step; Default = @default; Tip = tip;
        Unit = unit; Options = options; Rebuild = rebuild; _value = @default;
    }

    public double Value
    {
        get => _value;
        set
        {
            double v = Math.Clamp(value, Min, Max);
            if (v == _value) return;
            _value = v;
            Changed?.Invoke(this);
        }
    }

    /// <summary>Set without raising <see cref="Changed"/> (loading saved settings).</summary>
    internal void LoadValue(double value) => _value = Math.Clamp(value, Min, Max);
    public bool On => _value >= .5;
    public int Index => (int)Math.Round(_value);
    public float F => (float)_value;
    public event Action<Setting>? Changed;

    public string Display()
    {
        if (AutoAt is { } auto && Math.Abs(_value - auto) < 1e-9) return "auto";
        if (Options != null) return Options[Math.Clamp(Index, 0, Options.Length - 1)];
        if (IsToggle) return On ? "on" : "off";
        string number = Step >= 1 ? _value.ToString("0", CultureInfo.InvariantCulture)
            : Step >= .1 ? _value.ToString("0.0", CultureInfo.InvariantCulture) : _value.ToString("0.00", CultureInfo.InvariantCulture);
        if (Describe != null) number += " " + Describe(_value);
        return Unit.Length == 0 ? number : Unit == "×" ? number + "×" : $"{number} {Unit}";
    }
}

/// <summary>
/// Player settings for the rewrite world: detail, view distances, effects, sky, camera and performance. Saved to
/// <c>user://rewrite_settings.cfg</c>. Adding a setting is one line here; the Esc menu builds its controls from
/// <see cref="All"/>, grouped by section.
/// </summary>
public static class GameSettings
{
    public static readonly List<Setting> All = new();
    private const string FilePath = "user://rewrite_settings.cfg";
    private static bool _loaded;
    // Multiplayer: the host's world settings applied on a client, and the player's own values to save meanwhile and to
    // restore when the session ends (GAMEPLAY_DESIGN.md §14.0: the host's time, weather, wind, sea; graphics stay one's own).
    private static readonly Dictionary<Setting, double> Own = new();

    /// <summary>Take a value from the host without saving it over the player's own.</summary>
    public static void Override(Setting s, double value)
    {
        if (!Own.ContainsKey(s)) Own[s] = s.Value;
        s.Value = value;
    }

    /// <summary>The session ended: the player's own values back.</summary>
    public static void ClearOverrides()
    {
        var own = Own.ToList();
        Own.Clear();
        foreach (var (s, v) in own) s.Value = v;
    }

    /// <summary>Settings that change the world everyone shares (the host's count), not how it is drawn.</summary>
    public static bool AffectsWorld(Setting s) => s.Key.StartsWith("time.") || (s.Key.StartsWith("sim.") && s.Key != "sim.weather_volume")
        || s.Key is "sky.clouds" or "sky.cloud_speed";

    private static Setting Add(Setting s) { All.Add(s); return s; }
    private static readonly string[] OffLowMediumHigh = { "off", "low", "medium", "high" };

    // ---- detail (tiles rebuild). Only decoration here: trees, rocks and logs are world objects, set per world
    // (New world tab), never switched by a graphics option.
    public static readonly Setting GrassDensity = Add(new("detail.grass_density", "Detail", "Grass density", 0, 3, .05, 1,
        "Grass tufts per square metre (1 = default; 0 = no grass).", "×", rebuild: true));
    public static readonly Setting GrassDistance = Add(new("detail.grass_distance", "Detail", "Grass distance", 40, 400, 5, 120,
        "How far away grass and plants are drawn.", "m", rebuild: true));
    // ---- view distance (tiles rebuild)
    public static readonly Setting TerrainDistance = Add(new("view.terrain", "View distance", "Terrain", 0, 3, 1, 1,
        "How far the terrain reaches before the horizon land. ~80 km is for testing (more distant tiles to build).",
        options: new[] { "~10 km", "~20 km", "~40 km", "~80 km" }, rebuild: true));
    public static readonly Setting HorizonLand = Add(new("view.horizon", "View distance", "Horizon land", 0, 2, 1, 2,
        "Coarse far land (and sea) beyond the terrain, out to ~100 or ~250 km, following the Earth's curve and fading " +
        "into the haze — no hard edge where the terrain stops.",
        options: new[] { "off", "~100 km", "~250 km" }));
    public static readonly Setting TreeDistance = Add(new("view.trees", "View distance", "Detailed trees", 0, 4, 1, 1,
        "Distance up to which full 3D trees are drawn.",
        options: new[] { "~400 m", "~800 m", "~1.6 km", "~3.2 km", "~6.4 km" }, rebuild: true));
    public static readonly Setting TreeFullDetail = Add(new("view.tree_full_detail", "View distance", "Full-detail trees", 60, 300, 10, 140,
        "How far the trees are drawn as models and cast their own shadows. Beyond, as pictures of themselves.", "m", rebuild: true));
    public static readonly Setting FarTreeDistance = Add(new("view.far_trees", "View distance", "Distant tree cards", 0, 4, 1, 1,
        "Distance up to which forests are drawn as simple tree cards.",
        options: new[] { "~3 km", "~6 km", "~12 km", "~24 km", "~48 km" }, rebuild: true));
    public static readonly Setting ScatterDistance = Add(new("view.scatter", "View distance", "Rocks, bushes and logs", .5, 4, .1, 1,
        "Multiplier on how far small objects stay visible.", "×", rebuild: true));

    // ---- light (live)
    public static readonly Setting Shadows = Add(new("fx.shadows", "Light and sky", "Shadows", 0, 3, 1, 2,
        "Sun shadow quality.", options: OffLowMediumHigh));
    public static readonly Setting ShadowDistance = Add(new("fx.shadow_distance", "Light and sky", "Shadow distance", 0, 3, 1, 2,
        "How far the sun's shadows reach. Further costs some sharpness up close and some frame time.",
        options: new[] { "450 m", "700 m", "1.2 km", "2 km" }, rebuild: true));

    // ---- sky (live)
    public static readonly Setting Clouds = Add(new("sky.clouds", "Light and sky", "Cloud cover", 0, 1, .05, .45,
        "Share of the sky covered by clouds (0 = clear). With simulated weather on, it sets how cloudy the weather tends to be (low: mostly clear days, high: mostly grey)."));
    public static readonly Setting CloudSpeed = Add(new("sky.cloud_speed", "Light and sky", "Wind strength", 0, 4, .1, 1,
        "Strength of the simulated wind (it veers and gusts by itself, storms blow harder): clouds, waves, grass and trees.", "×"));

    // ---- time (live)
    public static readonly Setting DayLength = Add(new("time.day_length", "Time", "Day length", 10, 1440, 10, 120,
        "Real minutes for one full in-game day (24 h). 120 = two hours; 1440 = real time.", "min"));
    public static readonly Setting DaylightShare = Add(new("time.daylight", "Time", "Daylight share", 0, 90, 5, 0,
        "Share of the day with the sun up. Auto: realistic, from the latitude where you are and the season. " +
        "Otherwise a percentage (e.g. 70 = long days, short nights).", "%") { AutoAt = 0 });
    public static readonly Setting Season = Add(new("time.season", "Time", "Season", 0, 3, 1, 1,
        "Sets how high the sun climbs and (with Auto daylight) how long days are.", options: new[] { "spring", "summer", "autumn", "winter" }));
    public static readonly Setting TimePaused = Add(new("time.paused", "Time", "Stop time", 0, 1, 1, 0,
        "Freeze the time of day (the Esc menu slider still sets it)."));

    // ---- simulation (live)
    public static readonly Setting WaterSimulation = Add(new("sim.water", "Simulation", "Local water simulation", 0, 1, 1, 1,
        "Simulated water around the player (G pour, J spring, H rain, K clear). Runs in a 128 m area that follows you.", rebuild: true));
    public static readonly Setting ActionText = Add(new("ui.action_text", "Interface", "Action text", 0, 1, 1, 1,
        "The bar over Alden's head while something takes time (making, gathering, felling, casting) also says what it is."));
    public static readonly Setting ShoulderAim = Add(new("ui.shoulder_aim", "Interface", "Over-the-shoulder aim", 0, 1, 1, 1,
        "With the bow in hand or while building, the camera moves over Alden's right shoulder so the aim (the screen's centre) " +
        "is not hidden behind him. Off: the camera stays straight behind (as before build 63)."));
    public static readonly Setting TestingTools = Add(new("sim.testing", "Simulation", "Testing tools", 0, 1, 1, 0,
        "For trying things out (D128): building needs no materials (blueprints are built at once), and the pack (I) gets buttons " +
        "that give materials, weapons and tools. A sandbox rule: in multiplayer the host's applies to everyone."));
    public static readonly Setting ShowSnapPoints = Add(new("ui.snap_points", "Interface", "Show snap points", 0, 1, 1, 1,
        "While building, small dots mark the snap points of the pieces near the ghost (blue), the ghost's own (yellow) and " +
        "those that meet (green). P while building switches them."));
    public static readonly Setting BowDrop = Add(new("ui.bow_drop", "Interface", "Bow aim", 0, 1, 1, 0,
        "Arrows fly in a real arc and drop with distance (D131). Allow for the drop: the shot is raised just enough to come down " +
        "on the point under the crosshair. Straight: the arrow leaves toward the crosshair and drops below it — you hold over " +
        "yourself (as in builds 63–66).", options: new[] { "allow for the drop", "straight (hold over yourself)" }));
    public static readonly Setting ArrowTrails = Add(new("ui.arrow_trails", "Interface", "Arrow trails", 0, 1, 1, 1,
        "A thin trail behind every arrow, fading in about a second: you see the arc it flew."));
    public static readonly Setting BowHand = Add(new("ui.bow_hand", "Interface", "Bow hand", 0, 1, 1, 0,
        "Which of Alden's hands holds the bow (the other draws the string).", options: new[] { "right", "left (as builds 63–67)" }));
    public static readonly Setting BlueprintShadows = Add(new("ui.blueprint_shadows", "Interface", "Blueprint shadows", 0, 1, 1, 0,
        "Whether placed blueprints (the see-through pieces waiting for materials) cast shadows. Off: as before (D134)."));
    public static readonly Setting NeedsOn = Add(new("sim.needs", "Simulation", "Hunger and cold", 0, 1, 1, 1,
        "Step 1 placeholder needs (D110): food, body warmth, wetness and health. Off: none of them change (testing the world)."));
    public static readonly Setting Animals = Add(new("sim.animals", "Simulation", "Animals", 0, 3, 1, 2,
        "How many animals live around the players (D120): deer, stags, foxes and wolves, by biome. A sandbox rule (in " +
        "multiplayer the host's applies to everyone).", options: new[] { "none", "few", "normal", "many" }));
    public static readonly Setting NightDarkness = Add(new("sim.night_darkness", "Simulation", "Night darkness", 0, 4, 1, 1,
        "How dark nights are on the land, as a sandbox rule (in multiplayer the host's applies to everyone): the light the " +
        "sky and the moon give the ground. The sky, moon, stars and clouds look the same. Normal = build 56.",
        options: new[] { "bright", "normal", "dark", "very dark", "pitch black" }));
    public static readonly Setting RainErosion = Add(new("sim.erosion", "Simulation", "Rain erosion", 0, 10, .25, 1,
        "Streams of rain water slowly wear the ground away and leave the soil where they slow down: at 1 a strong rain " +
        "stream cuts about 2 cm an hour, so gullies take many storms. 0 = off. Around the player (the water simulation's " +
        "128 m), stored like digging.", "×"));
    public static readonly Setting WeatherOn = Add(new("sim.weather", "Simulation", "Weather", 0, 1, 1, 1,
        "Simulated weather: fronts every few game hours bring clouds, rain, storms or snow, more often in wet climates. " +
        "Off: the Cloud cover setting and H (rain) only."));
    // ---- Audio (round 29, Tom: "an audio tab in the options"): its own tab in the menu.
    public static readonly Setting MasterVolume = Add(new("audio.master", "Audio", "Master volume", 0, 1.5, .05, 1,
        "Everything the game plays. 0 = silent.", "×"));
    public static readonly Setting WeatherVolume = Add(new("sim.weather_volume", "Audio", "Weather sounds (all)", 0, 1.5, .05, 1,
        "Thunder, rain and wind together (simulated weather model). 0 = silent.", "×"));
    public static readonly Setting RainVolume = Add(new("audio.rain", "Audio", "Rain", 0, 1.5, .05, 1,
        "Rain on the ground and water: a soft hiss in drizzle, a roar in a downpour, drops ticking in light rain.", "×"));
    public static readonly Setting RainTone = Add(new("audio.rain_tone", "Audio", "Rain tone", 0, 1, .05, .35,
        "Soft (0: muffled, as heard from under a roof or through a hood) to crisp (1: build 39's bright hiss).", ""));
    public static readonly Setting WindVolume = Add(new("audio.wind", "Audio", "Wind", 0, 1.5, .05, 1,
        "The wind rushing, rising and falling with gusts.", "×"));
    public static readonly Setting ThunderVolume = Add(new("audio.thunder", "Audio", "Thunder", 0, 1.5, .05, 1,
        "Thunder: a crack close by, a long low roll from far away (it arrives after distance ÷ 343 m/s).", "×"));
    public static readonly Setting RainFrequency = Add(new("sim.rain_frequency", "Simulation", "Rain frequency", .3, 2.5, .05, 1,
        "How often weather fronts bring rain (1 = as the climate says).", "×"));
    public static readonly Setting RainStrength = Add(new("sim.rain", "Simulation", "Rain strength", .1, 4, .1, 1,
        "How hard it rains when rain is on (H). 1 = a heavy storm, exaggerated so runoff shows within a minute.", "×"));

    // ---- camera and performance (live)
    public static readonly Setting Fov = Add(new("view.fov", "Camera and performance", "Field of view", 50, 110, 1, 70, "Vertical field of view.", "°"));
    public static readonly Setting AntiAliasing = Add(new("perf.aa", "Camera and performance", "Anti-aliasing", 0, 4, 1, 1,
        "Edge smoothing. TAA is the smoothest but blends past frames: moving waves and the character can leave a faint " +
        "ghost (the water has no motion data). SMAA: sharp, no ghosting. FSR 2: temporal like TAA, sharper, and upscales " +
        "with Render scale below 1. (MSAA is not offered: it breaks the water's screen reads.)",
        options: new[] { "off", "FXAA", "TAA", "SMAA", "FSR 2" }));
    public static readonly Setting RenderScale = Add(new("perf.scale", "Display", "Render scale", .5, 1, .05, 1,
        "Render the 3D view at a lower resolution and upscale (AMD FSR) for more frames per second.", "×"));
    public static readonly Setting VSync = Add(new("perf.vsync", "Display", "V-Sync", 0, 1, 1, 1, "Synchronise to the monitor (no tearing)."));
    public static readonly Setting MaxFps = Add(new("perf.max_fps", "Display", "Frame rate limit", 0, 240, 10, 0,
        "0 = unlimited.", "fps"));

    /// <summary>Raised after any setting changes (after <see cref="Setting.Changed"/>).</summary>
    public static event Action<Setting>? Changed;

    static GameSettings()
    {
        foreach (var s in All) s.Changed += x => { Changed?.Invoke(x); Save(); };
    }

    /// <summary>Load saved values once (missing or damaged entries keep their defaults).</summary>
    public static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        var file = new ConfigFile();
        if (file.Load(FilePath) != Error.Ok) return;
        foreach (var s in All)
        {
            var v = file.GetValue("settings", s.Key, s.Default);
            if (v.VariantType is Variant.Type.Float or Variant.Type.Int) s.LoadValue(v.AsDouble());
        }
    }

    /// <summary>A benchmark is changing settings: nothing is written until it ends (D146: a benchmark that hung and was
    /// killed left its test profile in Tom's settings file).</summary>
    public static bool SaveSuspended { get; set; }

    public static void Save()
    {
        if (!_loaded || SaveSuspended) return;
        var file = new ConfigFile();
        foreach (var s in All) file.SetValue("settings", s.Key, Own.TryGetValue(s, out double own) ? own : s.Value);
        file.Save(FilePath);
    }

    public static void ResetSection(string section)
    {
        foreach (var s in All) if (s.Section == section) s.Value = s.Default;
    }

}
