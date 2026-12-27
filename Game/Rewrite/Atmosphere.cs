using System;
using System.Collections.Generic;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// Sun, moon, sky, clouds, air and rain, after Salt &amp; Timber (D312): everything follows from the sun's height
/// (<see cref="SkyLight"/>) and from the weather. One look, no versions.
/// * One directional light: the sun, at night the moon. Its energy already holds the cloud's shade over the viewer; the
///   shaders put in the difference elsewhere (Light.gdshaderinc), so ordinary materials near the player dim with it too.
/// * The sky shader draws the clouds from the map that also throws their shadows. They drift steadily with the wind.
/// * The air is Godot's own exponential fog taking the sky's colour, and a thin even volumetric fog for the sun to stand in.
/// * Rain weather closes the sky (a grey sheet), dims the sun and thickens the air. Rain and snow are GPU particles that end
///   on whatever is above the ground (a height field round the camera), so they stay out from under roofs.
/// </summary>
public sealed partial class Atmosphere : Node3D
{
    public DirectionalLight3D Sun { get; } = new()
    {
        Name = "Sun", ShadowEnabled = true, LightAngularDistance = .55f, ShadowBias = .05f, ShadowNormalBias = 1.6f, ShadowBlur = 1,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowBlendSplits = true,
        DirectionalShadowMaxDistance = 1200, DirectionalShadowSplit1 = .022f, DirectionalShadowSplit2 = .085f, DirectionalShadowSplit3 = .32f,
        DirectionalShadowFadeStart = .85f, DirectionalShadowPancakeSize = 60, LightVolumetricFogEnergy = 1.4f,
    };
    public Godot.Environment Environment { get; private set; } = null!;
    /// <summary>Towards the sun, at night towards the moon.</summary>
    public Vector3 SunDirection { get; private set; } = Vector3.Up;
    /// <summary>What one unit of the hour's exposure is, for things that bring their own light into the picture.</summary>
    public float Exposure { get; private set; } = .4f;
    public Wind Wind { get; } = new();

    // ---- weather, set by WorldLab each frame
    /// <summary>Rain switched on by hand (H).</summary>
    public bool Raining { get; set; }
    /// <summary>0 … 1: rain or snow falling at the player.</summary>
    public float Precipitation { get; set; }
    public bool Snowing { get; set; }
    public bool Thunder { get; set; }
    /// <summary>Cloud amount of the weather, 0 … 1; NaN: the Cloud cover setting decides.</summary>
    public float WeatherClouds { get; set; } = float.NaN;
    /// <summary>0 open … 1 closed forest over the player.</summary>
    public float Canopy { get; set; }
    /// <summary>The land's mean height above the sea within ~10 km: clouds float above that.</summary>
    public float RegionalGround { get; set; }
    public float SeaLevel { get; set; }
    /// <summary>Captures and benchmarks: this cloud cover, whatever the weather.</summary>
    public float? ForceClouds { get; set; }
    /// <summary>Tests: rain out of a mostly open sky.</summary>
    public bool ForceSunShower { get; set; }
    /// <summary>Take the next frame's weather at once instead of easing towards it (after a jump).</summary>
    public bool SnapExposure { get; set; }
    /// <summary>Ground height (m) of whatever stands highest at a scene x, z.</summary>
    public Func<float, float, float>? SurfaceY { get; set; }

    /// <summary>0 … 1: a roof or a ledge over the player (muffles the rain).</summary>
    public float Sheltered { get; private set; }
    /// <summary>0 … 1: wet leaves dripping over the player, for the sound.</summary>
    public float LeafDrip => _wetness * Mathf.Clamp(Canopy * 1.5f, 0, 1);
    /// <summary>0 day … 1 night.</summary>
    public float Night => 1 - Mathf.Clamp(_daylight, 0, 1);

    // ---- multiplayer: the host's clocks
    /// <summary>Seconds the sea has been moving, the same for every player.</summary>
    public double OceanTime { get; private set; }
    public void FollowOceanTime(double hostTime, double delta, bool snap) =>
        OceanTime = snap || Math.Abs(hostTime - OceanTime) > 2 ? hostTime : OceanTime + (hostTime - OceanTime) * Math.Min(1, delta * .5);
    /// <summary>How high the wind has built the sea (Waves.cs): 0.5 calm … 3 storm; follows it over minutes.</summary>
    public float SeaState { get; private set; }
    private readonly double[] _ripples = new double[6];
    /// <summary>How far the clouds have drifted (the first two; the rest are kept for the save and network format).</summary>
    public double[] CloudDrift { get => new[] { _driftX, _driftZ, 0, 0, 0, 0, 0 }; set => FollowCloudDrift(value); }
    public void FollowCloudDrift(double[] drift) { if (drift.Length >= 2) (_driftX, _driftZ) = (drift[0], drift[1]); }
    private double _driftX = 3100, _driftZ = 900;

    /// <summary>Rain wetness of the ground, 0 … 1.</summary>
    public (float Wetness, float Puddles) Wetness => (_wetness, 0);
    public void SetWetness(float wetness, float puddles = 0) => _wetness = wetness;
    private float _wetness;

    private readonly ShaderMaterial _sky = new();
    private MeshInstance3D _shafts = null!;
    private ShaderMaterial _shaftMaterial = null!;
    private Image _cloudImage = null!;
    private Camera3D? _camera;
    private GpuParticles3D _rain = null!, _snow = null!;
    private StandardMaterial3D _rainMaterial = null!, _snowMaterial = null!;
    private GpuParticlesCollisionHeightField3D _roof = null!;
    private float _cover = .47f, _overcast, _precipitation, _base = 1500, _under, _daylight, _elevation, _wide = 1;
    private bool _started;
    private double _time, _shelterTimer;

    // storm outflow (simulated weather)
    private Vector2? _steer;
    private float _steerSpeed;
    private IReadOnlyList<WeatherField.Cell>? _cells;
    private double _cellsX, _cellsZ;
    public IReadOnlyList<WeatherField.Cell>? Cells => _cells;

    public override void _Ready()
    {
        _cloudImage = SkyLight.CloudMap(1024);
        var mips = (Image)_cloudImage.Duplicate();
        mips.GenerateMipmaps();
        var map = ImageTexture.CreateFromImage(mips);
        RenderingServer.GlobalShaderParameterSet("cloud_map", map);
        _mapKeep = map;
        _sky.Shader = GD.Load<Shader>("res://Game/Rewrite/Sky.gdshader");
        _sky.SetShaderParameter("billows", SkyLight.Billows());
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, ProcessMode = Sky.ProcessModeEnum.Realtime, RadianceSize = Sky.RadianceSizeEnum.Size256 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.14f, AdjustmentContrast = 1.05f,
            SsaoEnabled = true, SsaoRadius = 1.6f, SsaoIntensity = 1.6f, SsaoLightAffect = .1f,
            SsilEnabled = true, SsilRadius = 6, SsilIntensity = .8f,
            GlowEnabled = true, GlowIntensity = .45f, GlowBloom = .02f, GlowHdrThreshold = 1.1f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogDensity = .00013f, FogAerialPerspective = 1, FogSkyAffect = 0, FogSunScatter = .08f,
            VolumetricFogEnabled = true, VolumetricFogDensity = .00022f, VolumetricFogAlbedo = new Color(.92f, .95f, 1), VolumetricFogLength = 420,
            VolumetricFogDetailSpread = 2.2f, VolumetricFogAnisotropy = .65f, VolumetricFogAmbientInject = .9f, VolumetricFogSkyAffect = 0,
            VolumetricFogTemporalReprojectionAmount = .93f,
        };
        AddChild(new WorldEnvironment { Environment = Environment });
        AddChild(Sun);
        BuildRain();
        GameSettings.Changed += OnSetting;
        ApplySettings();
    }
    private Texture2D? _mapKeep;

    public override void _ExitTree() => GameSettings.Changed -= OnSetting;

    /// <summary>The camera: the light shafts under water stand in front of it.</summary>
    public void AttachCamera(Camera3D camera)
    {
        _camera = camera;
        _shaftMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Rewrite/WaterShafts.gdshader"), RenderPriority = 100 };
        _shafts = new MeshInstance3D
        {
            Name = "WaterShafts", Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _shaftMaterial, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16384, Position = new Vector3(0, 0, -1),
        };
        camera.AddChild(_shafts);
        ApplySettings();
    }

    /// <summary>Metres of water over the camera (0 or less: in the air).</summary>
    public void SetUnderwater(float depth) => _under = Math.Max(depth, 0);

    /// <summary>The simulated weather at the player: surface wind and the storms around (null: no simulation).</summary>
    public void SetSimulatedWeather(Vector2? steer, float steerSpeed, IReadOnlyList<WeatherField.Cell>? cells, double x, double z)
    {
        _steer = steer; _steerSpeed = steerSpeed; _cells = cells; _cellsX = x; _cellsZ = z;
    }

    /// <summary>Once a frame, after the weather, the underwater depth and the camera are known.</summary>
    /// <param name="camera">In the scene; the scene's origin lies at (<paramref name="originX"/>, <paramref name="originZ"/>) in the world.</param>
    public void Update(double delta, SkyState sky, double originX, double originZ, Vector3 camera)
    {
        float dt = (float)delta;
        _time += delta;
        OceanTime += delta;
        float ease = SnapExposure || !_started ? 1 : 1 - MathF.Exp(-dt / 6);
        SnapExposure = false; _started = true;

        // Weather, eased: how much cloud, how closed the grey sheet under it, how hard it falls.
        float falling = Raining ? .7f : Mathf.Clamp(Precipitation, 0, 1);
        float amount = float.IsNaN(WeatherClouds) ? GameSettings.Clouds.F : Mathf.Clamp(WeatherClouds, 0, 1);
        float cover = amount < .01f ? 0 : .12f + .74f * amount;
        float closed = Math.Max(Mathf.SmoothStep(.02f, .3f, falling), .75f * Mathf.SmoothStep(.8f, 1, amount));
        if (ForceSunShower) { cover = .5f; closed = .12f; }
        if (ForceClouds is { } fixedCover) { cover = fixedCover; closed = 0; }
        _cover = Mathf.Lerp(_cover, cover, ease);
        _overcast = Mathf.Lerp(_overcast, closed, ease);
        _precipitation = Mathf.Lerp(_precipitation, falling, ease);
        _base = Mathf.Lerp(_base, SeaLevel + RegionalGround + 1500, ease);
        float sunny = Mathf.Clamp(_elevation / 30, 0, 1) * (1 - _overcast);
        _wetness = falling > .02f && !Snowing ? Math.Min(1, _wetness + dt * (.004f + .02f * falling)) : Math.Max(0, _wetness - dt / 360 * (.35f + sunny));

        // Wind, and the clouds drifting steadily with it (never with its gusts).
        float storm = Mathf.SmoothStep(.35f, .9f, falling) * (Thunder ? 1 : .6f);
        double hours = sky.Day * 24 + sky.Hour;
        if (_steer is { } steer)
        {
            var (outDir, outSpeed) = Outflow();
            Wind.UpdateSimulated(delta, hours, steer, _steerSpeed, outDir, outSpeed, storm, 77);
        }
        else Wind.Update(delta, hours, storm, 77);
        double drift = delta * (4 + Wind.SteadySpeed);
        _driftX = (_driftX - Wind.Direction.X * drift) % SkyLight.CloudTile;
        _driftZ = (_driftZ - Wind.Direction.Y * drift) % SkyLight.CloudTile;
        var offset = new Vector2((float)Wrap(originX + _driftX, SkyLight.CloudTile), (float)Wrap(originZ + _driftZ, SkyLight.CloudTile));

        // Sun or moon.
        _elevation = (float)sky.SunElevation;
        var light = SkyLight.At(_elevation);
        Exposure = light.Exposure; _daylight = light.Daylight;
        var sun = GameClock.Direction(sky.SunElevation, sky.SunAzimuth);
        var moon = GameClock.Direction(sky.MoonElevation, sky.MoonAzimuth);
        float full = .5f - .5f * MathF.Cos((float)sky.MoonPhase * Mathf.Tau);
        float moonlight = light.Night * Mathf.SmoothStep(-1, 8, (float)sky.MoonElevation) * (.12f + .88f * full);
        bool night = _elevation < -4;
        SunDirection = night ? moon : sun;
        // (NightDarkness: a rule of the game, from bright to pitch black)
        float dark = Mathf.Lerp(1, NightLight, light.Night);
        var through = night ? new Vector3(.55f, .72f, 1) * (.0075f * moonlight * light.Exposure * dark) : light.Sun;
        float here = 1 - .8f * Coverage(camera, offset);
        float strength = Math.Max(Math.Max(through.X, through.Y), Math.Max(through.Z, 1e-6f));
        var colour = through / strength;
        Sun.LightColor = new Color(colour.X, colour.Y, colour.Z).LinearToSrgb();
        Sun.LightEnergy = strength * SkyLight.SunStrength / Mathf.Pi * (1 - .93f * _overcast) * here;
        Sun.Visible = strength > 1e-4f && SunDirection.Y > -.03f;
        Sun.LookAtFromPosition(Vector3.Zero, -SunDirection, Math.Abs(SunDirection.Y) > .99f ? Vector3.Right : Vector3.Up);

        Global("viewer", camera);
        Global("sun_direction", SunDirection);
        Global("wind_time", (float)(OceanTime % 4000));
        Global("cloud_offset", offset);
        Global("cloud_cover", _cover);
        Global("cloud_base", _base);
        Global("cloud_here", here);
        Global("terrain_fold", new Vector2((float)Wrap(originX, 65536), (float)Wrap(originZ, 65536)));
        Global("world_origin", new Vector2((float)Wrap(originX, 1024), (float)Wrap(originZ, 1024)));
        Global("rain_wetness", new Vector2(_wetness, 0));

        // The sea: swell built by the wind, ripples running before it.
        float state = Waves.StateFor(Wind.SteadySpeed);
        SeaState = SeaState <= 0 || ease >= 1 ? state : Mathf.Lerp(SeaState, state, 1 - MathF.Exp(-dt / 60));
        Global("sea_state", SeaState);
        Global("swell_phase", Waves.Phases(originX, originZ, OceanTime));
        Ripple(0, .25f, .75, 114); Ripple(2, -.3f, 1.15, 45); Ripple(4, 0, 2.1, 11);
        Global("ripple_near", new Vector4((float)_ripples[0], (float)_ripples[1], (float)_ripples[2], (float)_ripples[3]));
        Global("ripple_far", new Vector2((float)_ripples[4], (float)_ripples[5]));
        void Ripple(int at, float turn, double speed, double tiles)
        {
            var way = Wind.Direction.Rotated(turn);
            double step = delta * speed * (.6 + .05 * Wind.SteadySpeed) * tiles / 1024;
            _ripples[at] = Wrap(_ripples[at] + way.X * step, 4); _ripples[at + 1] = Wrap(_ripples[at + 1] + way.Y * step, 4);
        }

        var skyLight = new Vector3(.36f, .5f, .78f) * ((.004f * dark + 1.15f * light.Daylight) * light.Exposure);
        _sky.SetShaderParameter("sun_true", sun);
        _sky.SetShaderParameter("sun_color", through * SkyLight.SunStrength * .62f);
        _sky.SetShaderParameter("sky_light", skyLight);
        _sky.SetShaderParameter("exposure", light.Exposure);
        _sky.SetShaderParameter("night", light.Night);
        _sky.SetShaderParameter("moon_direction", moon);
        _sky.SetShaderParameter("moon_phase", (float)sky.MoonPhase);
        _sky.SetShaderParameter("star_turn", sky.Stars);
        _sky.SetShaderParameter("overcast", _overcast);
        _sky.SetShaderParameter("jitter_time", GameSettings.AntiAliasing.Index is 2 or 4 ? (float)(_time * 7 % 1) * 173 : 0f);
        Environment.AmbientLightEnergy = dark;
        // Under the trees and under a closed sky the eye opens a little, over a second or two.
        _wide = Mathf.Lerp(_wide, 1 + (.9f * Mathf.Clamp(Canopy, 0, 1) + 1.1f * _overcast) * light.Daylight, ease >= 1 ? 1 : 1 - MathF.Exp(-dt * .8f));
        Environment.TonemapExposure = _wide;

        // Air: a little thicker while the sun is low, and in rain.
        float low = 1 - Mathf.SmoothStep(4, 34, _elevation), veil = _precipitation * _precipitation;
        bool under = _under > 0;
        Environment.VolumetricFogEnabled = !under;
        Environment.VolumetricFogDensity = .00003f + .00015f * low;
        Environment.FogDensity = under ? .045f : .000022f + .000025f * low + .0012f * veil + .00012f * _overcast;
        Environment.FogAerialPerspective = under ? 0 : 1;
        Environment.FogSunScatter = under ? .02f : .08f * (1 - _overcast);
        _shafts.Visible = under;
        _sky.SetShaderParameter("under", under ? 1f : 0f);
        if (under)
        {
            // Water is a thick blue-green fog that gets darker with depth, and red is the first colour to go.
            var glow = new Color(.12f, .46f, .53f);
            Environment.FogLightColor = glow;
            Environment.FogLightEnergy = (.01f + 2.6f * light.Daylight * (1 - .5f * _overcast)) * light.Exposure * MathF.Exp(-_under * .05f);
            var linear = glow.SrgbToLinear() * Environment.FogLightEnergy;
            var water = new Vector3(linear.R, linear.G, linear.B);
            _sky.SetShaderParameter("water_light", water);
            Global("water_light", water);
            _shaftMaterial.SetShaderParameter("water_light", water);
            _shaftMaterial.SetShaderParameter("strength", Sun.Visible ? (1 - _overcast) * here * Mathf.SmoothStep(.03f, .3f, SunDirection.Y) : 0f);
            Sun.LightColor *= new Color(MathF.Exp(-.12f * (_under + 3)), .95f, 1);
        }
        UpdateRain(delta, camera, skyLight);
    }

    private static void Global(string name, Variant value) => RenderingServer.GlobalShaderParameterSet(name, value);
    private static double Wrap(double v, double period) => v - Math.Floor(v / period) * period;

    /// <summary>The light of night on a dark-night rule (sim.night_darkness): bright … pitch black.</summary>
    private static float NightLight => GameSettings.NightDarkness.Index switch { 0 => 1.8f, 1 => 1, 2 => .5f, 3 => .25f, _ => .06f };

    /// <summary>Common.gdshaderinc's cloud_coverage between the viewer and the sun.</summary>
    private float Coverage(Vector3 at, Vector2 offset)
    {
        var d = SunDirection / Math.Max(SunDirection.Y, .08f);
        int n = _cloudImage.GetWidth();
        double u = Wrap((at.X + offset.X + d.X * (_base + 250 - at.Y)) / SkyLight.CloudTile, 1) * n, v = Wrap((at.Z + offset.Y + d.Z * (_base + 250 - at.Y)) / SkyLight.CloudTile, 1) * n;
        int x = (int)u, y = (int)v;
        float fx = (float)(u - x), fy = (float)(v - y);
        float Shape(int i, int j) => _cloudImage.GetPixel((x + i) % n, (y + j) % n).R;
        float shape = Mathf.Lerp(Mathf.Lerp(Shape(0, 0), Shape(1, 0), fx), Mathf.Lerp(Shape(0, 1), Shape(1, 1), fx), fy);
        return Mathf.SmoothStep(1 - _cover, 1.32f - _cover, shape);
    }

    /// <summary>Gust fronts blowing out of storms nearby: direction and extra speed.</summary>
    private (Vector2 Dir, float Speed) Outflow()
    {
        if (_cells == null) return (Vector2.Zero, 0);
        Vector2 sum = Vector2.Zero; float best = 0;
        foreach (var c in _cells)
        {
            double ox = _cellsX - c.X, oz = _cellsZ - c.Z, d = Math.Sqrt(ox * ox + oz * oz) + 1;
            // Strongest under and just outside the core (the downdraft spreading out), fading by ~3 radii.
            float s = (float)(c.Intensity * 14 * Math.Exp(-Math.Pow(d / (c.Radius * 2.2), 2)));
            if (s <= .05f) continue;
            sum += new Vector2((float)(ox / d), (float)(oz / d)) * s;
            best = Math.Max(best, s);
        }
        return (sum.LengthSquared() > 1e-6f ? sum.Normalized() : Vector2.Zero, best);
    }

    // ------------------------------------------------------------------ rain and snow

    private void BuildRain()
    {
        _roof = new GpuParticlesCollisionHeightField3D
        {
            Name = "RainRoof", Size = new Vector3(48, 60, 48), Resolution = GpuParticlesCollisionHeightField3D.ResolutionEnum.Resolution512,
            UpdateMode = GpuParticlesCollisionHeightField3D.UpdateModeEnum.WhenMoved, Visible = false,
        };
        AddChild(_roof);
        (_rain, _rainMaterial) = Fall("Rain", 7000, 1.3, new Vector2(.012f, .55f), GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity, 14, 18, 1.5f);
        (_snow, _snowMaterial) = Fall("Snow", 6000, 9, new Vector2(.035f, .035f), GpuParticles3D.TransformAlignEnum.ZBillboard, 1.4f, 2.2f, 12);
    }

    private (GpuParticles3D, StandardMaterial3D) Fall(string name, int amount, double life, Vector2 size, GpuParticles3D.TransformAlignEnum align, float slow, float fast, float spread)
    {
        var fade = new Gradient();
        fade.SetColor(0, Colors.White); fade.SetColor(1, new Color(1, 1, 1, 0)); fade.SetOffset(0, .25f);
        var soft = new GradientTexture2D { Gradient = fade, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(.5f, 0), Width = 32, Height = 32 };
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoTexture = soft,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled, DisableReceiveShadows = true,
        };
        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(20, 2, 20),
            Direction = Vector3.Down, Spread = spread, InitialVelocityMin = slow, InitialVelocityMax = fast, Gravity = Vector3.Zero,
            CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact, ScaleMin = .6f, ScaleMax = 1.25f,
        };
        var particles = new GpuParticles3D
        {
            Name = name, Amount = amount, Lifetime = life, Preprocess = life, LocalCoords = false, Emitting = false, Visible = false, FixedFps = 0, Interpolate = false,
            TransformAlign = align, ProcessMaterial = process, DrawPass1 = new QuadMesh { Size = size, Material = material },
            VisibilityAabb = new Aabb(new Vector3(-40, -40, -40), new Vector3(80, 80, 80)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(particles);
        return (particles, material);
    }

    private void UpdateRain(double delta, Vector3 camera, Vector3 skyLight)
    {
        bool falls = _precipitation > .03f && _under <= 0;
        _roof.Visible = falls;
        foreach (var (particles, material, on) in new[] { (_rain, _rainMaterial, falls && !Snowing), (_snow, _snowMaterial, falls && Snowing) })
        {
            if (particles.Emitting != on) { particles.Emitting = on; particles.Visible = on; if (on) particles.Restart(); }
            if (!on) continue;
            bool snow = particles == _snow;
            // They start above the camera and upwind of it, so they pass it on their way down.
            float fall = snow ? 1.8f : 16, up = snow ? 9 : 14;
            var drift = new Vector3(Wind.Direction.X, 0, Wind.Direction.Y) * Math.Min(Wind.SteadySpeed * (snow ? .5f : .6f), snow ? 4 : 10);
            var way = (Vector3.Down * fall + drift).Normalized();
            particles.GlobalPosition = camera + Vector3.Up * up - drift * (up / fall);
            var process = (ParticleProcessMaterial)particles.ProcessMaterial;
            process.Direction = way;
            particles.AmountRatio = Mathf.Clamp(MathF.Pow(_precipitation, .7f), .1f, 1);
            float grey = skyLight.Dot(new Vector3(.3f, .5f, .2f)) * (snow ? 1.5f : 1.15f);
            material.AlbedoColor = new Color(grey * .95f, grey, grey * 1.06f, snow ? .9f : .3f).LinearToSrgb() with { A = snow ? .9f : .3f };
        }
        if (falls)
        {
            // (its picture of the roofs is only taken when it moves)
            var step = new Vector3(MathF.Round(camera.X / 6) * 6, MathF.Round(camera.Y / 6) * 6, MathF.Round(camera.Z / 6) * 6);
            if (_roof.GlobalPosition.DistanceSquaredTo(step) > .1f) _roof.GlobalPosition = step;
        }
        if ((_shelterTimer -= delta) <= 0)
        {
            _shelterTimer = .3;
            float top = SurfaceY?.Invoke(camera.X, camera.Z) ?? float.MinValue;
            Sheltered = top > camera.Y + .4f ? 1 : 0;
        }
    }

    // ------------------------------------------------------------------ settings

    private void OnSetting(Setting s) => ApplySettings();

    private void ApplySettings()
    {
        int shadows = GameSettings.Shadows.Index;
        Sun.ShadowEnabled = shadows > 0;
        Sun.DirectionalShadowMaxDistance = GameSettings.ShadowDistance.Index switch { 0 => 450, 1 => 700, 3 => 2000, _ => 1200 };
        RenderingServer.DirectionalShadowAtlasSetSize(shadows == 1 ? 2048 : 4096, false);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(shadows switch
        {
            1 => RenderingServer.ShadowQuality.SoftVeryLow, 2 => RenderingServer.ShadowQuality.SoftLow, _ => RenderingServer.ShadowQuality.SoftMedium,
        });
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Math.Max(.0001f, GameSettings.MasterVolume.F)));
        AudioServer.SetBusMute(0, GameSettings.MasterVolume.F <= .001f);
        if (GetViewport() is { } view)
        {
            view.Msaa3D = Viewport.Msaa.Disabled; // the water's screen reads break with MSAA
            int aa = GameSettings.AntiAliasing.Index;
            view.ScreenSpaceAA = aa switch { 1 => Viewport.ScreenSpaceAAEnum.Fxaa, 3 => Viewport.ScreenSpaceAAEnum.Smaa, _ => Viewport.ScreenSpaceAAEnum.Disabled };
            view.UseTaa = aa == 2;
            float scale = GameSettings.RenderScale.F;
            // FSR 2 is temporal anti-aliasing and upscaling in one (at scale 1 it only smooths); otherwise FSR 1 upscales.
            view.Scaling3DMode = aa == 4 ? Viewport.Scaling3DModeEnum.Fsr2 : scale < .999f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
            view.Scaling3DScale = scale;
        }
        if (_camera != null) _camera.Fov = GameSettings.Fov.F;
        DisplayServer.WindowSetVsyncMode(GameSettings.VSync.On ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = (int)GameSettings.MaxFps.Value;
    }

    /// <summary>What the sky and the weather do now (F9 dump, multiplayer test logs).</summary>
    public string DebugInfo() => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"""
        Sun {_elevation:0.0}°, light {Sun.LightEnergy:0.00} {Sun.LightColor.ToHtml(false)}, exposure {Exposure:0.00}
        Clouds: cover {_cover:0.00}, base {_base:0} m, grey sheet {_overcast:0.00}, drift ({_driftX:0}, {_driftZ:0})
        Storm {(Thunder ? "over the player" : "none")}, {_cells?.Count ?? 0} cells near
        Wind: {Wind.Speed:0.0} m/s from {Wind.Compass()} (steady {Wind.SteadySpeed:0.0}, gust {Wind.Gust:0.00})
        Weather input: precipitation {Precipitation:0.00}{(Snowing ? " snow" : "")}, clouds {WeatherClouds:0.00}, wetness {_wetness:0.00}, sheltered {Sheltered:0}, canopy {Canopy:0.00}
        Water: camera {_under:0.0} m under, time {OceanTime:0.0}
        """);
}
