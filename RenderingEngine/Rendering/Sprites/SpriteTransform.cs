using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>moves sprites into camera space, directly or through a mirror</summary>
internal sealed class SpriteTransform
{
    private readonly RenderContext _context;
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteViewSelector _viewSelector;

    public SpriteTransform(RenderContext context)
    {
        _context = context;
        _frames = context.SpriteFrames;
        _viewSelector = new SpriteViewSelector(_frames);
    }

    /// <summary>the width of the widest tile the sprite can show</summary>
    public float WidestView(SpriteDefinition sprite) => _viewSelector.WidestView(sprite);

    /// <summary>
    /// chooses the tile <paramref name="s"/> shows to the camera and moves its points into camera space.
    /// Returns the sprite to draw: <paramref name="s"/> itself, or a copy of it for a mirrored view.
    /// The copies come from object pools, and their view state from the frame buffer's copy arena.
    /// </summary>
    public RenderableSprite Place(RenderableSprite s, in SpriteCamera camera)
    {
        RenderableSprite placed = camera.View is null ? s : Copy(s);

        _viewSelector.DetermineAngle(placed, camera.Eye, camera.AnimationSeconds);

        ref SpriteFrame frame = ref _frames.For(placed);

        if (frame.ViewResized)
        {
            Vector2 halfWidth = new(frame.Length * 0.5f, 0f);
            frame.PointA = placed.Location - halfWidth;
            frame.PointB = placed.Location + halfWidth;
        }
        else
        {
            frame.PointA = placed.PointA;
            frame.PointB = placed.PointB;
        }

        // projection changes it for wall sprites, so every frame starts from the view's own
        frame.Flipped = frame.ViewFlipped ^ camera.Mirrored;
        frame.IntersectsView = false;
        frame.Rotated = camera.ToCamera(placed.Location);

        if (placed is RenderableFloorSprite floorSprite)
        {
            frame.R1 = camera.ToCamera(frame.PointA);
            frame.R2 = camera.ToCamera(frame.PointB);
            frame.R3 = camera.ToCamera(floorSprite.PointC);
            frame.R4 = camera.ToCamera(floorSprite.PointD);
        }
        else if (placed is RenderableWallSprite)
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

    private RenderableSprite Copy(RenderableSprite s)
    {
        RenderableSprite copy = s switch
        {
            RenderableFloorSprite => _context.MirroredFloorSprite.GetOrCreate(),
            RenderableWallSprite => _context.MirroredWallSprite.GetOrCreate(),
            _ => _context.MirroredBasicSprite.GetOrCreate()
        };

        copy.Sprite = s.Sprite;
        copy.CopyPlacementFrom(s);
        copy.Index = _frames.AcquireCopy();

        return copy;
    }
}
