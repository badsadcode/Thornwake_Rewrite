using System;
using System.Threading.Tasks;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// The sea's waves of Waves.gdshaderinc once more on the CPU, for whoever swims and for boats later, and the ripples' texture
/// (after Salt &amp; Timber). Everything is a pure function of world place, time and the sea's state.
/// </summary>
public static class Waves
{
    private static readonly (double X, double Z, double Length, double Height)[] Swells =
        { (.864, .503, 38, .26), (.419, .908, 23, .13), (.941, -.339, 13, .065), (.704, .710, 7.5, .03) };
    private const double SurfPeriod = 4000.0 / 571, K = Math.Tau / 1024;

    /// <summary>How high a steady wind (m/s) builds the sea: 0.5 calm … 3 storm.</summary>
    public static float StateFor(float wind) => Mathf.Clamp(.35f + wind / 10, .5f, 3);

    /// <summary>The four swells' phases at a world place and time, as the shader wants them (swell_phase).</summary>
    public static Vector4 Phases(double x, double z, double time)
    {
        var p = new Vector4();
        for (int i = 0; i < 4; i++)
        {
            var w = Swells[i];
            double k = Math.Tau / w.Length, at = k * (w.X * x + w.Z * z) - Math.Sqrt(9.81 * k) * time;
            p[i] = (float)(at - Math.Floor(at / Math.Tau) * Math.Tau);
        }
        return p;
    }

    /// <summary>Height of the sea over its mean level. <paramref name="coast"/>: WaterShore.CoastAt; <paramref name="depth"/>
    /// of the still water, negative on land.</summary>
    public static double Height(double x, double z, double time, double depth, (float Gx, float Gz, float Exposure) coast, double state)
    {
        double share = Smooth(1.5, 11, depth) * (.2 + .8 * coast.Exposure), sum = 0;
        if (share > 0)
        {
            var phase = Phases(x, z, time);
            for (int i = 0; i < 4; i++) sum += Swells[i].Height * Math.Sin(phase[i]);
        }
        double slope = Math.Sqrt(coast.Gx * coast.Gx + coast.Gz * coast.Gz);
        return sum * state * share + Surf(x, z, time % 4000, depth, coast.Exposure * Smooth(.0005, .004, slope) * (1 - Smooth(.12, .3, slope)), state);
    }

    private static double Surf(double x, double z, double time, double depth, double open, double state)
    {
        double off = depth * 20;
        if (open < .02 || off > 130 || off < -45) return 0;
        x -= Math.Floor(x / 1024) * 1024; z -= Math.Floor(z / 1024) * 1024;
        double phase = Phase(off), n = Math.Floor(phase), since = phase - n;
        double limit = .6 * Math.Max(depth, 0), far = 1 - Smooth(70, 130, off), steep = 1 - Smooth(12, 60, off);
        double tall = Math.Min(Tall(n) * far, limit), coming = Math.Min(Tall(n + 1) * far, limit);
        double y = tall * Math.Pow(Math.Max(1 - since / .85, 0), 1.3 + .7 * steep) + coming * Smooth(.45 + .39 * steep, 1, since) - .22 * (tall + (coming - tall) * since);
        double last = Phase(0), m = Math.Floor(last), q = last - m;
        double run = q < .3 ? Math.Sin(q / .3 * Math.PI / 2) : .5 + .5 * Math.Cos((q - .3) / .7 * Math.PI);
        return y + .3 * Tall(m) * run * Math.Exp(-Math.Max(off, 0) / 9) * (1 - Smooth(25, 45, -off));

        double Phase(double o) => (time + 3.89 * Math.Sqrt(Math.Max(o, 0) + 8)) / SurfPeriod
            + .28 * Math.Sin(x * K * 4 + 1.3 * Math.Sin(z * K * 2)) + .22 * Math.Sin(z * K * 5 + 1.7 * Math.Sin(x * K * 3));
        double Tall(double wave) => .65 * open * (.6 + .4 * Math.Clamp(state, 0, 2)) * (.45 + .55 * (wave * .618034 % 1)) * (.75 + .25 * Math.Sin(x * K * 6 + z * K * 7 + wave * 2.4));
    }

    private static double Smooth(double a, double b, double v)
    {
        v = Math.Clamp((v - a) / (b - a), 0, 1);
        return v * v * (3 - 2 * v);
    }

    private static ImageTexture? _ripples;
    /// <summary>Tiling ripples: slope in r and g, height in b. Main thread; made once, ~0.3 s.</summary>
    public static ImageTexture Ripples => _ripples ??= MakeRipples();
    public static void Release() => _ripples = null;

    private static ImageTexture MakeRipples()
    {
        const int n = 512;
        var height = new float[n * n];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++) height[y * n + x] = .5f + SkyLight.Fbm((float)x / n, (float)y / n, 6, 5, 31, .55f) * .7f;
        });
        var data = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n], dy = height[(y + 1) % n * n + x] - height[(y + n - 1) % n * n + x];
                int i = (y * n + x) * 4;
                data[i] = Byte(.5f + dx * 7); data[i + 1] = Byte(.5f + dy * 7); data[i + 2] = Byte(height[y * n + x]); data[i + 3] = 255;
            }
        var image = Image.CreateFromData(n, n, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);

        static byte Byte(float v) => (byte)Math.Clamp(v * 255 + .5f, 0, 255);
    }
}
