using Godot;
using Thornwake.WorldGen;

namespace Thornwake.Rewrite;

/// <summary>The rock looks (<see cref="RockTextures"/>) as one texture array, shared by the terrain and the rocks.</summary>
public static class RockTextureArray
{
    private static Texture2DArray? _saltColor, _saltBump;

    /// <summary>Salt &amp; Timber's stone (BadRocks) for the same looks, 512 px: colour and bumps.</summary>
    public static Texture2DArray SaltColor => _saltColor ??= Salt("color");
    public static Texture2DArray SaltBump => _saltBump ??= Salt("normal");

    private static Texture2DArray Salt(string kind)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (var look in RockTextures.Names)
        {
            var image = GD.Load<Texture2D>($"res://Assets/Rocks/SaltTimber/{look}_{kind}.png").GetImage();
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
    public static void Release() { _saltColor?.Dispose(); _saltBump?.Dispose(); _saltColor = _saltBump = null; }
}
