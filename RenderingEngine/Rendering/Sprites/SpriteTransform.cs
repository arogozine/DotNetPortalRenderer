using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>moves sprites into camera space, directly or through a mirror</summary>
internal sealed class SpriteTransform
{
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteViewSelector _viewSelector;

    /// <param name="viewSelector">can be shared with other threads</param>
    public SpriteTransform(SpriteFrameBuffer frames, SpriteViewSelector viewSelector)
    {
        _frames = frames;
        _viewSelector = viewSelector;
    }

    public void ResetFrame() => _frames.ResetCopies();

    /// <summary>the width of the widest tile the sprite can show</summary>
    public float WidestView(MapSprite sprite) => _viewSelector.WidestView(sprite);

    /// <summary>
    /// chooses the tile the sprite shows to the camera and moves its points into camera space.
    /// Returns the sprite to draw, which has a frame of its own in a mirrored view.
    /// </summary>
    /// <param name="stateIndex">the index of <paramref name="state"/></param>
    public SpriteInstance Place(int stateIndex, in SpriteState state, in SpriteCamera camera)
    {
        SpriteInstance placed = new(stateIndex, camera.View is null ? stateIndex : _frames.AcquireCopy());
        ref SpriteFrame frame = ref _frames.For(placed);
        MapSprite sprite = state.Sprite;

        // the slot keeps the view it showed last, which is only of use while it shows the same sprite
        if (!ReferenceEquals(frame.Sprite, sprite))
        {
            frame.Sprite = sprite;
            frame.Texture = sprite.Texture;
            frame.Length = sprite.Length;
            frame.ViewResized = false;
        }

        _viewSelector.DetermineAngle(in state, ref frame, camera.Eye, camera.AnimationSeconds);

        if (frame.ViewResized)
        {
            Vector2 halfWidth = new(frame.Length * 0.5f, 0f);
            frame.PointA = state.Location - halfWidth;
            frame.PointB = state.Location + halfWidth;
        }
        else
        {
            frame.PointA = state.PointA;
            frame.PointB = state.PointB;
        }

        // projection changes it for wall sprites, so every frame starts from the view's own
        frame.Flipped = frame.ViewFlipped ^ camera.Mirrored;
        frame.IntersectsView = false;
        frame.View = camera.View;
        frame.Rotated = camera.ToCamera(state.Location);

        if (sprite is MapFloorSprite floorSprite)
        {
            Vector2 offset = state.Offset;

            frame.R1 = camera.ToCamera(frame.PointA);
            frame.R2 = camera.ToCamera(frame.PointB);
            frame.R3 = camera.ToCamera(floorSprite.PointC + offset);
            frame.R4 = camera.ToCamera(floorSprite.PointD + offset);
        }
        else if (sprite is MapWallSprite)
        {
            frame.R1 = camera.ToCamera(frame.PointA);
            frame.R2 = camera.ToCamera(frame.PointB);
        }
        else
        {
            // a face sprite is turned to the camera, around its centre
            (float textureWidth, _) = frame.Texture.GetScaledDimensions();
            (float xOffset, _) = frame.Texture.GetSpriteOffsets();

            // the offset is part of the image, so it is mirrored with it
            bool mirrored = frame.Texture.RenderingOptions.IsFlippedX ^ frame.Flipped;
            float centre = frame.Rotated.X + (mirrored ? xOffset : -xOffset);

            frame.R1 = new Vector2(centre - textureWidth / 2, frame.Rotated.Y);
            frame.R2 = new Vector2(centre + textureWidth / 2, frame.Rotated.Y);
        }

        return placed;
    }
}
