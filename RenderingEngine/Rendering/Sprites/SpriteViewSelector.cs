using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using Tooling;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>the animation frame and view angle a sprite shows to an eye</summary>
internal sealed class SpriteViewSelector
{
    private readonly SpriteFrameBuffer _frames;

    // the sprite's texture with the tile of another view, kept so that changing views does not allocate
    private readonly Dictionary<(GameTextureInfo, GameTexture), GameTextureInfo> _viewTextures = [];
    private readonly Dictionary<SpriteDefinition, float> _widestViews = new(ReferenceEqualityComparer.Instance);

    public SpriteViewSelector(SpriteFrameBuffer frames)
    {
        _frames = frames;
    }

    /// <param name="eye">where the sprite is seen from, in map coordinates</param>
    public void DetermineAngle(RenderableSprite s, Vector2 eye, float animationSeconds)
    {
        SpriteDefinition sprite = s.Sprite;

        if (!HasViews(sprite, out GameSpriteAnimation? animation))
        {
            _frames.For(s).ViewFlipped = false;
            return;
        }

        (float mx, float my) = s.Location;
        float dx = eye.X - mx;
        float dy = eye.Y - my;

        ref SpriteFrame frame = ref _frames.For(s);

        // the view is chosen by where the eye is relative to where the sprite faces
        float angleToEye = MathFormulas.ClampAngle(MathF.Atan2(dy, dx) - sprite.Facing);

        TextureAngle[][] frames = animation.AnimationToAngleToTexture;
        TextureAngle selectedAngle = SelectView(frames[SelectFrame(frames.Length, animation.FrameSeconds, animationSeconds)], angleToEye);

        // two views can share a tile and differ only by the mirroring
        frame.ViewFlipped = selectedAngle.Flipped;

        if (frame.Texture.Texture != selectedAngle.Texture)
        {
            // the shared sprite is not changed
            frame.Texture = ViewTexture(sprite.Texture, selectedAngle.Texture);

            (float width, _) = frame.Texture.GetScaledDimensions();

            frame.Length = width;
            frame.ViewResized = selectedAngle.Texture != sprite.Texture.Texture;
        }
    }

    /// <summary>the width of the widest tile the sprite can show</summary>
    public float WidestView(SpriteDefinition sprite)
    {
        if (!HasViews(sprite, out GameSpriteAnimation? animation))
        {
            return sprite.Texture.GetScaledDimensions().Width;
        }

        if (!_widestViews.TryGetValue(sprite, out float widest))
        {
            (widest, _) = sprite.Texture.GetScaledDimensions();

            foreach (TextureAngle view in animation.AnimationToAngleToTexture.SelectMany(static angles => angles))
            {
                (float width, _) = ViewTexture(sprite.Texture, view.Texture).GetScaledDimensions();
                widest = MathF.Max(widest, width);
            }

            _widestViews.Add(sprite, widest);
        }

        return widest;
    }

    private GameTextureInfo ViewTexture(GameTextureInfo original, GameTexture tile)
    {
        if (!_viewTextures.TryGetValue((original, tile), out GameTextureInfo? texture))
        {
            texture = original.Copy(tile);
            _viewTextures.Add((original, tile), texture);
        }

        return texture;
    }

    /// <summary>whether the sprite shows different tiles by angle or time</summary>
    public static bool HasViews(SpriteDefinition sprite, [NotNullWhen(true)] out GameSpriteAnimation? animation)
    {
        animation = sprite.AnimationAngle;

        return animation is { AnimationToAngleToTexture.Length: > 0 };
    }

    /// <summary>the animation frame shown <paramref name="seconds"/> into the animation.</summary>
    internal static int SelectFrame(int frameCount, float frameSeconds, float seconds)
    {
        if (frameCount <= 1 || frameSeconds <= 0f)
        {
            return 0;
        }

        return float.ConvertToIntegerNative<int>(seconds / frameSeconds) % frameCount;
    }

    /// <summary>the view whose angle is closest to <paramref name="angle"/>, measuring across the 0 / 2π seam.</summary>
    internal static TextureAngle SelectView(ReadOnlySpan<TextureAngle> views, float angle)
    {
        const float twoPi = 2 * MathF.PI;

        TextureAngle selected = views[0];
        float closest = float.MaxValue;

        for (int i = 0; i < views.Length; i++)
        {
            float distance = MathF.Abs(angle - views[i].Angle);
            distance = distance > MathF.PI ? twoPi - distance : distance;

            if (distance < closest)
            {
                closest = distance;
                selected = views[i];
            }
        }

        return selected;
    }
}
