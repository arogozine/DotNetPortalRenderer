using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>AI Assisted: the animation frame and view angle a sprite shows to the player</summary>
internal sealed class SpriteViewSelector
{
    private readonly SpriteFrameBuffer _frames;

    public SpriteViewSelector(SpriteFrameBuffer frames)
    {
        _frames = frames;
    }

    // AI Assisted
    public void DetermineAngle(RenderableSprite s, PlayerFrame player)
    {
        SpriteDefinition sprite = s.Sprite;

        if (sprite.AnimationAngle is not { AnimationToAngleToTexture.Length: > 0 } animation)
        {
            return;
        }

        (float mx, float my) = s.Location;
        float dx = player.X - mx;
        float dy = player.Y - my;

        ref SpriteFrame frame = ref _frames.For(s);

        // the view is chosen by where the player stands relative to where the sprite faces
        frame.AngleToPlayer = MathFormulas.ClampAngle(MathF.Atan2(dy, dx) - sprite.Facing);

        TextureAngle[][] frames = animation.AnimationToAngleToTexture;
        TextureAngle selectedAngle = SelectView(frames[SelectFrame(frames.Length, animation.FrameSeconds, player.AnimationSeconds)], frame.AngleToPlayer);

        // two views can share a tile and differ only by the mirroring
        frame.Flipped = selectedAngle.Flipped;

        if (frame.Texture.Texture != selectedAngle.Texture)
        {
            // AI Assisted: the copy belongs to this view, the shared sprite is not changed
            frame.Texture = sprite.Texture.Copy(selectedAngle.Texture);

            (float width, _) = frame.Texture.GetScaledDimensions();

            (float x, float y) = sprite.Location;

            float rx1 = x - width * 0.5f;
            float rx2 = x + width * 0.5f;
            float ry1 = y;
            float ry2 = y;

            frame.Length = width;
            frame.PointA = new Vector2(rx1, ry1);
            frame.PointB = new Vector2(rx2, ry2);
        }
    }

    /// <summary>AI Assisted: the animation frame shown <paramref name="seconds"/> into the animation.</summary>
    internal static int SelectFrame(int frameCount, float frameSeconds, float seconds)
    {
        if (frameCount <= 1 || frameSeconds <= 0f)
        {
            return 0;
        }

        return float.ConvertToIntegerNative<int>(seconds / frameSeconds) % frameCount;
    }

    /// <summary>AI Assisted: the view whose angle is closest to <paramref name="angle"/>, measuring across the 0 / 2π seam.</summary>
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
