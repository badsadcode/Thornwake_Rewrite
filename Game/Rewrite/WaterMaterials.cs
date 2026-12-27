using Godot;

namespace Thornwake.Rewrite;

/// <summary>
/// The water's two materials: the sea's moving surface (Water.gdshader), and rivers, lakes and simulated water
/// (WaterFresh.gdshader). Every tile's water mesh has a part for each kind of water (D284).
/// </summary>
public sealed class WaterMaterials
{
    /// <summary>The parts of a tile's water mesh, in the order of the kind codes (sea 0, river ⅓, lake ⅔ and pond 1).</summary>
    public const int Sea = 0, River = 1, Lake = 2, Parts = 3;

    private readonly ShaderMaterial _sea = Create("Water"), _fresh = Create("WaterFresh");

    private static ShaderMaterial Create(string shader)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>($"res://Game/Rewrite/{shader}.gdshader") };
        m.SetShaderParameter("waves", Waves.Ripples);
        return m;
    }

    /// <summary>The material of one part (<see cref="Sea"/>, <see cref="River"/>, <see cref="Lake"/>).</summary>
    public ShaderMaterial this[int part] => part == Sea ? _sea : _fresh;

    /// <summary>Rivers, lakes and simulated water.</summary>
    public ShaderMaterial Fresh => _fresh;

    /// <summary>Which part a square of the water mesh belongs to, from its corners' highest kind code (COLOR.g).</summary>
    public static int PartOf(float kindCode) => kindCode < 1f / 6 ? Sea : kindCode < .5f ? River : Lake;
}
