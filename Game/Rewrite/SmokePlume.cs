using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// Smoke rising from a torch or a campfire, drifting off with the wind: puffs of Tom's smoke texture
/// (<c>Assets/Effects/smoke_puff.png</c>), each turned its own way and slowly spinning, so the one picture never repeats
/// visibly. The particles live in the world (they stay behind when the torch moves) and sit on their own render layer,
/// which the torch's light skips (lit from a few cm away they burned to white, D98).
/// </summary>
public sealed partial class SmokePlume : CpuParticles3D
{
    public enum Kind { Torch, Campfire }
    public const uint SmokeLayer = 1u << 19;
    private const string TexturePath = "res://Assets/Effects/smoke_puff.png";

    private readonly Kind _kind;
    /// <summary>The wind it drifts with (Atmosphere.Wind).</summary>
    public Wind? Wind { get; set; }
    private StandardMaterial3D _material = null!;
    private bool _burning;

    public SmokePlume(Kind kind, Wind? wind)
    {
        _kind = kind; Wind = wind;
        Name = kind == Kind.Torch ? "Smoke" : "FlameSmoke"; // ("Flame…": shown only while the fire burns, like its flames)
        LocalCoords = false; Randomness = .5f;
        EmissionShape = EmissionShapeEnum.Sphere; Direction = Vector3.Up;
        AngleMin = 0; AngleMax = 360;
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; Layers = SmokeLayer;
        Build();
        Emitting = false; // (until it burns)
    }

    /// <summary>Burning: smoke comes (a torch lit, a campfire with fuel and finished).</summary>
    public bool Burning
    {
        get => _burning;
        set { _burning = value; if (IsInsideTree()) Emitting = value; } // (Godot warns when set before)
    }

    public override void _EnterTree() => Emitting = _burning;

    public override void _Process(double delta)
    {
        if (!Emitting) return;
        // Up, and off with the wind (gusts included); a campfire's plume rises higher before it bends.
        var w = Wind is { } wind ? new Vector3(wind.Direction.X, 0, wind.Direction.Y) * Mathf.Min(wind.Speed, 18) : Vector3.Zero;
        Gravity = _kind == Kind.Torch ? Vector3.Up * .35f + w * .16f : Vector3.Up * .45f + w * .12f;
    }

    private void Build()
    {
        var ramp = new Gradient();
        {
            // The texture's grey carries the shape; lit by the scene, so the ramp is near white: a warm breath over the
            // flame, then pale grey thinning out (grey × grey under daylight read nearly black).
            if (_kind == Kind.Torch)
            {
                // (Tom: it started too far off the torch — the first puffs were clear and tiny, seen only once the wind
                // had carried them off; now visible from the flame's tip, denser, more of them)
                ramp.SetColor(0, new Color(1f, .82f, .62f, .32f));
                ramp.AddPoint(.05f, new Color(1f, .95f, .9f, .45f));
                ramp.AddPoint(.5f, new Color(.95f, .95f, .95f, .24f));
                ramp.SetColor(1, new Color(.95f, .95f, .95f, 0f));
                Amount = 36; Lifetime = 2.6; Position = new Vector3(0, .68f, 0); EmissionSphereRadius = .03f;
                Spread = 12; InitialVelocityMin = .25f; InitialVelocityMax = .5f; DampingMin = .2f; DampingMax = .5f;
                ScaleAmountMin = .18f; ScaleAmountMax = .28f; ScaleAmountCurve = Curve(.8f, 1.4f, 2.4f);
            }
            else
            {
                ramp.SetColor(0, new Color(1f, .82f, .62f, 0f));
                ramp.AddPoint(.06f, new Color(1f, .96f, .92f, .55f));
                ramp.AddPoint(.45f, new Color(.95f, .95f, .95f, .3f));
                ramp.SetColor(1, new Color(.95f, .95f, .95f, 0f));
                Amount = 32; Lifetime = 6.5; Position = new Vector3(0, .6f, 0); EmissionSphereRadius = .2f;
                Spread = 10; InitialVelocityMin = .5f; InitialVelocityMax = .85f; DampingMin = .1f; DampingMax = .25f;
                ScaleAmountMin = .45f; ScaleAmountMax = .7f; ScaleAmountCurve = Curve(.45f, 1.7f, 3f);
            }
            AngularVelocityMin = -14; AngularVelocityMax = 14;
        }
        ColorRamp = ramp;
        _material = Material();
        Mesh = new QuadMesh { Size = Vector2.One, Material = _material };
    }

    private static Curve Curve(float a, float b, float c)
    {
        var curve = new Curve { MaxValue = 3 };
        curve.AddPoint(new Vector2(0, a)); curve.AddPoint(new Vector2(.5f, b)); curve.AddPoint(new Vector2(1, c));
        return curve;
    }

    private static StandardMaterial3D Material()
    {
        return new StandardMaterial3D
        {
            AlbedoColor = Colors.White, AlbedoTexture = GD.Load<Texture2D>(TexturePath), VertexColorUseAsAlbedo = true,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true, // (without it every particle is drawn 1 m wide: a white ball)
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled, Roughness = 1,
            // (no backlight: with it the scan's sonar wave stopped drawing while a torch smoked, D141)
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Lambert,
        };
    }
}
