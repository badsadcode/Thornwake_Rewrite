using System;
using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// The weather where the player is, from the world's weather (<see cref="WeatherField"/>: systems, fronts and thunderstorm
/// cells passing over), changing over seconds to minutes. Where it is freezing, or the ground is snowy, it snows.
/// </summary>
public sealed class Weather
{
    /// <summary>0 clear … 1 overcast.</summary>
    public float Cloudiness { get; private set; } = .4f;
    /// <summary>0 none, ~0.3 light, ~0.6 heavy, ~0.9 storm.</summary>
    public float Precipitation { get; private set; }
    public bool Snow { get; private set; }
    public bool Thunder { get; private set; }
    /// <summary>Thunderstorm cells within 70 km: lightning and the wind read them.</summary>
    public readonly System.Collections.Generic.List<WeatherField.Cell> NearCells = new();

    public void Update(WeatherField field, double realSeconds, double gameHours, double x, double z, double temperature, double groundSnow, bool settleNow)
    {
        var here = field.At(x, z, gameHours);
        field.Cells(x, z, gameHours, 70000, NearCells);
        float cloud = (float)here.Cloud, rain = (float)here.Precip;
        Snow = temperature < 1 || (groundSnow > .45 && temperature < 4);
        Thunder = here.Convective > .35 && temperature > 6 && !Snow;
        float rate = settleNow ? 1 : (float)realSeconds / 25;
        Cloudiness = Mathf.MoveToward(Cloudiness, rain > 0 ? Math.Max(cloud, rain * .95f + .05f) : cloud, rate);
        Precipitation = Mathf.MoveToward(Precipitation, rain, rate * .8f);
    }
}
