using System;
using System.Threading.Tasks;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// What the sun and the sky look like at a height of the sun, worked out from light scattering in the air (after Salt &amp;
/// Timber; the same air as in Sky.gdshader), and the two textures its clouds are made of. Pure functions; Atmosphere.cs
/// applies them. All light is already multiplied by the exposure of the hour (dark noon, open night), so tone mapping stays
/// the same all day and torches, lava and glowing things keep their strength.
/// </summary>
public static class SkyLight
{
    /// <summary>The cloud map repeats after this many metres (CLOUD_TILE in Common.gdshaderinc).</summary>
    public const double CloudTile = 14000;
    private const float Ground = 6360000, Top = 6420000;
    public const float SunStrength = 22;
    private static readonly Vector3 Rayleigh = new(5.8e-6f, 13.5e-6f, 33.1e-6f), Ozone = new(.65e-6f, 1.88e-6f, .085e-6f);

    /// <param name="Night">0 day … 1 night.</param>
    /// <param name="Daylight">0 … 1, how much the sky lights.</param>
    /// <param name="Sun">What the air lets through of the sun, by colour, times the exposure.</param>
    public readonly record struct State(float Exposure, float Night, float Daylight, Vector3 Sun);

    /// <param name="elevation">Of the sun, in degrees, also below the horizon.</param>
    public static State At(float elevation)
    {
        float night = Mathf.SmoothStep(-1.5f, -8, elevation);
        float exposure = Mathf.Lerp(.72f, .33f, Mathf.SmoothStep(0, 40, elevation)) * Mathf.Lerp(1.6f, 1, Mathf.SmoothStep(-1, 7, elevation));
        // (the eye keeps up with the falling light: by ratio, from sunset on)
        exposure *= MathF.Pow(6 / exposure, Mathf.SmoothStep(1, -6, elevation));
        float e = Mathf.DegToRad(Math.Max(elevation, .1f));
        var sun = Through(new Vector3(MathF.Cos(e), MathF.Sin(e), 0)) * Mathf.SmoothStep(-1.2f, .8f, elevation);
        return new State(exposure, night, Mathf.SmoothStep(-8, 25, elevation), sun * exposure);
    }

    private static Vector3 Through(Vector3 direction)
    {
        var p = new Vector3(0, Ground + 200, 0);
        // (in doubles: the squares of the Earth's radius leave no metres in a float)
        double b = (double)p.Y * direction.Y, c = (double)p.Y * p.Y - (double)Top * Top;
        float step = (float)(Math.Sqrt(Math.Max(b * b - c, 0)) - b) / 100;
        var depth = Vector3.Zero;
        for (int i = 0; i < 100; i++)
        {
            float h = Math.Max((p + direction * step * (i + .5f)).Length() - Ground, 0);
            depth += (Rayleigh * MathF.Exp(-h / 8000) + Ozone * Math.Max(0, 1 - Math.Abs(h - 25000) / 15000) + Vector3.One * 6.6e-6f * MathF.Exp(-h / 1200)) * step;
        }
        return new Vector3(MathF.Exp(-depth.X), MathF.Exp(-depth.Y), MathF.Exp(-depth.Z));
    }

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
    internal static float Fbm(float u, float v, int cells, int octaves, uint seed, float gain = .5f)
    {
        float sum = 0, amp = 1, total = 0;
        for (int o = 0; o < octaves; o++, cells *= 2, amp *= gain)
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
