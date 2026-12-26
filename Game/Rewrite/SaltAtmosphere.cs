using System;
using System.Threading.Tasks;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// Salt &amp; Timber's light (setting <see cref="GameSettings.AtmosphereStyle"/>, D310): the sun's colour and strength as the air
/// lets them through, the light on its clouds and the colours of its sky, from the sun's height. The same air as in
/// SkySaltTimber.gdshader. Everything is given already multiplied by that game's exposure of the hour (dark noon, open night),
/// so the rest of Thornwake keeps its amounts of light. Pure functions; <see cref="Atmosphere"/> applies them.
/// </summary>
public static class SaltAtmosphere
{
    /// <summary>The cloud map repeats after this many metres.</summary>
    public const double CloudPeriod = 14000;
    private const float Ground = 6360000, Top = 6420000, SunStrength = 22;
    private static readonly Vector3 Blue = new(5.8e-6f, 13.5e-6f, 33.1e-6f), Ozone = new(.65e-6f, 1.88e-6f, .085e-6f);

    public static bool On => GameSettings.AtmosphereStyle.Index == 1;

    /// <param name="Sun">Linear colour × energy of the sunlight on the ground.</param>
    /// <param name="CloudSun">On the clouds: the sun's, at night the moon's.</param>
    /// <param name="Horizon">Mean colour of the sky near the horizon; <paramref name="Zenith"/>: overhead.</param>
    public readonly record struct State(float Exposure, float Night, Vector3 Sun, Vector3 CloudSun, Vector3 CloudSky, Vector3 Horizon, Vector3 Zenith);

    private static float _at = float.NaN;
    private static State _state;

    /// <param name="elevation">Of the real sun, in degrees, also below the horizon.</param>
    /// <param name="moon">0 … 1: how much moonlight there is.</param>
    public static State At(float elevation, float moon)
    {
        if (!(Math.Abs(elevation - _at) < .02f)) { _at = elevation; _state = Compute(elevation); }
        // (the moon only shows once the sun is gone)
        return _state with { CloudSun = _state.CloudSun + new Vector3(.55f, .72f, 1) * (.6f * moon * _state.Night) };
    }

    private static State Compute(float elevation)
    {
        float night = Mathf.SmoothStep(-1.5f, -8, elevation), daylight = Mathf.SmoothStep(-8, 25, elevation);
        float exposure = Mathf.Lerp(Mathf.Lerp(.72f, .33f, Mathf.SmoothStep(0, 40, elevation)) * Mathf.Lerp(1.6f, 1, Mathf.SmoothStep(-1, 7, elevation)), 6, night); // (that game's dusk is darker)
        float e = Mathf.DegToRad(elevation);
        var sun = new Vector3(MathF.Cos(e), MathF.Sin(e), 0);
        var through = Exp(-Depth(new Vector3(0, Ground + 200, 0), new Vector3(sun.X, Math.Max(sun.Y, .002f), 0).Normalized(), 100))
            * Mathf.SmoothStep(-1.2f, .8f, elevation);
        var horizon = Vector3.Zero;
        for (int i = 0; i < 4; i++) // (half round: the other half is the same)
        {
            float a = (i + .5f) * Mathf.Pi / 4;
            horizon += Sky(new Vector3(MathF.Cos(a), .05f, MathF.Sin(a)).Normalized(), sun) / 4;
        }
        var dark = new Vector3(.007f, .013f, .03f) * night;
        return new State(exposure, night, through * (SunStrength / Mathf.Pi * exposure), through * (SunStrength * .62f * exposure),
            new Vector3(.36f, .5f, .78f) * ((.004f + 1.15f * daylight) * exposure), horizon * exposure + dark, Sky(new Vector3(0, 1, 0), sun) * exposure + dark);
    }

    // The shader's air_colour.
    private static Vector3 Sky(Vector3 dir, Vector3 sun)
    {
        var eye = new Vector3(0, Ground + 300, 0);
        float reach = ToEdge(eye, dir), walked = 0, mu = dir.Dot(sun);
        float gasPhase = 3 / (16 * Mathf.Pi) * (1 + mu * mu), dustPhase = (1 - .78f * .78f) / (4 * Mathf.Pi * MathF.Pow(1 + .78f * .78f - 1.56f * mu, 1.5f));
        Vector3 depth = Vector3.Zero, light = Vector3.Zero;
        for (int i = 0; i < 14; i++)
        {
            float a = (i + .5f) / 14, b = (i + 1) / 14f, ds = reach * b * b - walked;
            walked += ds;
            var p = eye + dir * (reach * a * a);
            float h = Math.Max(p.Length() - Ground, 0);
            var loss = Loss(h) * ds;
            float lit = Mathf.SmoothStep(-.12f, .02f, p.Normalized().Dot(sun) + MathF.Sqrt(2 * h / Ground));
            var gas = Blue * (MathF.Exp(-h / 8000) * ds);
            var dust = Vector3.One * (6e-6f * MathF.Exp(-h / 1200) * ds);
            light += Exp(-(depth + loss * .5f) - Depth(p, sun, 5)) * lit * (gas * gasPhase + dust * dustPhase);
            light += Exp(-depth) * (gas + dust) * new Vector3(.75f, .9f, 1) * (lit * .022f * Math.Clamp(sun.Y * 3 + .35f, 0, 1));
            depth += loss;
        }
        return light * SunStrength;
    }

    private static Vector3 Loss(float h) => Blue * MathF.Exp(-h / 8000) + Ozone * Math.Max(0, 1 - Math.Abs(h - 25000) / 15000) + Vector3.One * (6.6e-6f * MathF.Exp(-h / 1200));

    private static Vector3 Depth(Vector3 p, Vector3 dir, int steps)
    {
        float ds = ToEdge(p, dir) / steps;
        var sum = Vector3.Zero;
        for (int i = 0; i < steps; i++) sum += Loss(Math.Max((p + dir * (ds * (i + .5f))).Length() - Ground, 0)) * ds;
        return sum;
    }

    // (in doubles: the squares of the Earth's radius leave no metres in a float)
    private static float ToEdge(Vector3 p, Vector3 d)
    {
        double b = (double)p.X * d.X + (double)p.Y * d.Y + (double)p.Z * d.Z;
        double c = (double)p.X * p.X + (double)p.Y * p.Y + (double)p.Z * p.Z - (double)Top * Top;
        return (float)(Math.Sqrt(Math.Max(b * b - c, 0)) - b);
    }

    private static Vector3 Exp(Vector3 v) => new(MathF.Exp(v.X), MathF.Exp(v.Y), MathF.Exp(v.Z));

    /// <summary>The cloud map: r = where clouds stand (broad shapes with round puffs on them), g = broad noise. Tiles; ~0.2 s.</summary>
    public static Image CloudMap(int size)
    {
        var data = new byte[size * size * 4];
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float wu = u + Fbm(u, v, 5, 3, 5) * .04f, wv = v + Fbm(u, v, 5, 3, 6) * .04f;
                float shape = (.5f + Fbm(u, v, 4, 5, 10) * .75f) * .62f + (1 - Puff(wu, wv, 9, 11)) * .26f + (1 - Puff(wu, wv, 23, 12)) * .12f;
                int i = (y * size + x) * 4;
                data[i] = (byte)(Math.Clamp(shape, 0, 1) * 255);
                data[i + 1] = (byte)(Math.Clamp(.5f + Fbm(u, v, 4, 7, 20) * .75f, 0, 1) * 255);
                data[i + 3] = 255;
            }
        });
        return Image.CreateFromData(size, size, false, Image.Format.Rgba8, data);
    }

    /// <summary>Round lumps in a tiling cube, three sizes: what eats into the clouds' edges. 64³, one channel.</summary>
    public static ImageTexture3D Billows()
    {
        const int n = 64;
        var slices = new Image[n];
        Parallel.For(0, n, z =>
        {
            var data = new byte[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    data[y * n + x] = (byte)(Math.Clamp(Lump(x, y, z, 6) * .55f + Lump(x, y, z, 12) * .3f + Lump(x, y, z, 24) * .15f, 0, 1) * 255);
            slices[z] = Image.CreateFromData(n, n, false, Image.Format.L8, data);
        });
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.L8, n, n, n, false, new Godot.Collections.Array<Image>(slices));
        return texture;

        static float Lump(int x, int y, int z, int cells)
        {
            float px = (float)x / n * cells, py = (float)y / n * cells, pz = (float)z / n * cells, near = 1;
            int cx = (int)px, cy = (int)py, cz = (int)pz;
            for (int k = -1; k <= 1; k++)
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        uint s = (uint)(((cz + k + cells) % cells) * 977 + cells);
                        float dx = cx + i + Random(cx + i, cy + j, cells, s) - px, dy = cy + j + Random(cx + i, cy + j, cells, s + 3) - py;
                        float dz = cz + k + Random(cx + i, cy + j, cells, s + 5) - pz;
                        near = Math.Min(near, dx * dx + dy * dy + dz * dz);
                    }
            return 1 - MathF.Sqrt(near);
        }
    }

    private static float Random(int x, int y, int period, uint seed)
    {
        x = (x % period + period) % period; y = (y % period + period) % period;
        uint h = seed * 2246822519u + (uint)x * 374761393u ^ (uint)y * 668265263u;
        h = (h ^ (h >> 15)) * 1274126177u; h = (h ^ (h >> 13)) * 2654435761u;
        return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
    }

    // Gradient noise in octaves, about -1 to 1.
    private static float Fbm(float u, float v, int cells, int octaves, uint seed)
    {
        float sum = 0, amp = 1, total = 0;
        for (int o = 0; o < octaves; o++, cells *= 2, amp *= .5f)
        {
            float x = u * cells, y = v * cells;
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y), n = cells;
            uint s = seed + (uint)o * 101;
            float fx = x - x0, fy = y - y0;
            float Corner(int i, int j) { var (sin, cos) = MathF.SinCos(Random(x0 + i, y0 + j, n, s) * MathF.Tau); return cos * (fx - i) + sin * (fy - j); }
            float a = fx * fx * fx * (fx * (fx * 6 - 15) + 10), b = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            sum += Mathf.Lerp(Mathf.Lerp(Corner(0, 0), Corner(1, 0), a), Mathf.Lerp(Corner(0, 1), Corner(1, 1), a), b) * 1.5f * amp;
            total += amp;
        }
        return sum / total;
    }

    // Distance to the nearest of scattered points, in cells.
    private static float Puff(float u, float v, int cells, uint seed)
    {
        float x = u * cells, y = v * cells, near = 9;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float dx = x0 + i + Random(x0 + i, y0 + j, cells, seed) - x, dy = y0 + j + Random(x0 + i, y0 + j, cells, seed + 7) - y;
                near = Math.Min(near, dx * dx + dy * dy);
            }
        return MathF.Sqrt(near);
    }
}
