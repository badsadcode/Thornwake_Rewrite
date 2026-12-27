using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// The column of ash and gas over an active volcano's lava lake (D258, D262): puffs of Tom's smoke texture (as
/// SmokePlume's), 70–680 m across, billowing up from the crater for over a minute to about a kilometre and bending off
/// with the wind; ash brown and grey with white steam among it, each puff its own shade, sunlit on top and dark underneath
/// (VolcanoSmoke.gdshader), fading in as it leaves the crater and away before it ends; its underside glowing red from the
/// lava at night. GPU particles in the node's own space, with a visibility box of their own (CPU particles reported an
/// empty box and were culled).
/// </summary>
public sealed partial class VolcanoSmoke : GpuParticles3D
{
    private const string TexturePath = "res://Assets/Effects/smoke_puff.png";
    private const string ShaderPath = "res://Game/Rewrite/VolcanoSmoke.gdshader";
    private readonly ParticleProcessMaterial _process;
    private readonly ShaderMaterial _material;
    private readonly CurveTexture _scale = Grow(.45f, 1.4f, 2.6f);

    /// <summary>0 day … 1 night: how much its underside glows.</summary>
    public float Dark { set => _material.SetShaderParameter("dark", value); }

    /// <summary>The wind it drifts with (Atmosphere.Wind).</summary>
    public Wind? Wind { get; set; }

    public VolcanoSmoke()
    {
        Name = "VolcanoSmoke";
        // (local: the node is moved over the crater when the scene's origin shifts, and its puffs move with it — in world
        // space they stayed at their old scene positions, the column jumping 1.5 km off the volcano at each shift, D264)
        LocalCoords = true; Randomness = .6f;
        VisibilityAabb = new Aabb(new Vector3(-1500, -150, -1500), new Vector3(3000, 2000, 3000));
        _process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, Direction = Vector3.Up, Spread = 22, EmissionSphereRadius = 150,
            InitialVelocityMin = 14, InitialVelocityMax = 22, DampingMin = .1f, DampingMax = .16f, ScaleMin = 150, ScaleMax = 260, ScaleCurve = _scale,
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -2, AngularVelocityMax = 2, Gravity = Vector3.Up * .05f,
        };
        ProcessMaterial = _process;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        _material.SetShaderParameter("puff", GD.Load<Texture2D>(TexturePath));
        DrawPass1 = new QuadMesh { Size = Vector2.One, Material = _material };
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Amount = 260;
        Lifetime = Preprocess = 75; // (already risen when the player arrives)
        Emitting = false;
    }

    private static CurveTexture Grow(float start, float middle, float end)
    {
        var curve = new Curve { MaxValue = 3 };
        curve.AddPoint(new Vector2(0, start)); curve.AddPoint(new Vector2(.4f, middle)); curve.AddPoint(new Vector2(1, end));
        return new CurveTexture { Curve = curve };
    }

    public override void _Process(double delta)
    {
        if (!Emitting) return;
        // Up, slowing as it rises, and off with the wind (gusts included).
        var w = Wind is { } wind ? new Vector3(wind.Direction.X, 0, wind.Direction.Y) * Mathf.Min(wind.Speed, 18) : Vector3.Zero;
        _process.Gravity = Vector3.Up * .05f + w * .06f;
    }
}
