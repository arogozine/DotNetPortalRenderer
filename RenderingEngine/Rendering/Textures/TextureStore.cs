using RenderingEngine.Rendering.Sprites;
using SoftwareRendererModels.Assets;
using System.Collections.Concurrent;

namespace RenderingEngine.Rendering.Textures;

/// <summary>
/// The textures of one session after palette, shade and transform are applied. Images are made on first use and kept.
/// Reads do not lock; two threads that miss at the same time may each make the image, and only the first one stored is used.
/// AI Assisted.
/// </summary>
internal sealed class TextureStore
{
    private readonly record struct Key(GameTexture Texture, int Palette, int Shade, TextureTransform Transform);

    private readonly ConcurrentDictionary<Key, BGRA[]> _images = [];

    /// <summary>the tiles the sprites of the session show by angle and time</summary>
    public SpriteViewSelector SpriteViews { get; } = new();

    public ref T GetBinaryRef<T>(GameTexture texture, int palette, int shade, TextureTransform transform)
        where T : unmanaged
    {
        BGRA[] binary = GetImage(new Key(texture, palette, shade, transform));
        ReadOnlySpan<T> span = MemoryMarshal.Cast<BGRA, T>(binary.AsSpan());
        return ref MemoryMarshal.GetReference(span);
    }

    private BGRA[] GetImage(Key key)
    {
        if (_images.TryGetValue(key, out BGRA[]? image))
        {
            return image;
        }

        return _images.GetOrAdd(key, MakeImage(key));
    }

    private BGRA[] MakeImage(Key key)
    {
        if (key.Transform == TextureTransform.Normal)
        {
            return CalculateTexture(key.Texture, key.Palette, key.Shade);
        }

        GameTexture texture = key.Texture;
        BGRA[] image = GetImage(key with { Transform = TextureTransform.Normal });

        if (key.Transform.HasFlag(TextureTransform.FlippedX))
        {
            image = TextureTransformHelper.FlipTextureX(texture.Height, texture.Width, image);
        }

        if (key.Transform.HasFlag(TextureTransform.FlippedY))
        {
            image = TextureTransformHelper.FlipTextureY(texture.Height, texture.Width, image);
        }

        if (key.Transform.HasFlag(TextureTransform.Rotated))
        {
            image = TextureTransformHelper.RotateTexture(texture.Height, texture.Width, image);
        }

        return image;
    }

    private static BGRA[] CalculateTexture(GameTexture gameTexture, int palette, int brightness)
    {
        if (gameTexture is BuildTexture buildTexture)
        {
            brightness = Math.Clamp(brightness, 0, 31);

            return buildTexture.Palettes.Apply(buildTexture.Lookup, palette, brightness);
        }

        if (gameTexture is DoomTexture doomTexture)
        {
            BGRA[] texture = new BGRA[doomTexture.Texture.Length];
            doomTexture.Texture.AsSpan().CopyTo(texture);

            TextureTransformHelper.ShadeInPlace(texture, brightness);

            return texture;
        }

        throw new NotSupportedException();
    }
}
