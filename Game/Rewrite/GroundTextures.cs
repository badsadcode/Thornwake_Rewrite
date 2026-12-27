using Godot;

namespace Thornwake.Rewrite;

/// <summary>The ground's textures (Assets/Terrain/SaltTimber) as texture arrays: colours, and surfaces (bumps, roughness).</summary>
public static class GroundTextures
{
    /// <summary>Salt &amp; Timber's ground (GroundSaltTimber.gdshaderinc), in the shader's order.</summary>
    private static readonly string[] SaltTimber = { "grass", "forest_floor", "rock", "gravel" };
    private static Texture2DArray? _saltColor, _saltSurface;
    public static Texture2DArray SaltColor => _saltColor ??= Layers("color");
    public static Texture2DArray SaltSurface => _saltSurface ??= Layers("surface");

    private static Texture2DArray Layers(string kind)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (var name in SaltTimber)
        {
            var image = GD.Load<Texture2D>($"res://Assets/Terrain/SaltTimber/{name}_{kind}.png").GetImage();
            if (image.IsCompressed()) image.Decompress();
            image.Convert(Image.Format.Rgba8);
            image.GenerateMipmaps();
            images.Add(image);
        }
        var array = new Texture2DArray();
        array.CreateFromImages(images);
        return array;
    }

    /// <summary>Free on scene exit (static Godot resources outliving the engine crash on shutdown).</summary>
    public static void Release() { _saltColor?.Dispose(); _saltSurface?.Dispose(); _saltColor = _saltSurface = null; }
}
