using SoftwareRendererModels.RenderState;
using Tooling;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// The tests for sprites that cannot be seen, from the cheapest to the one that needs projection.
/// AI Assisted.
/// </summary>
internal sealed class SpriteCuller
{
    private readonly int _width;
    private readonly int _height;

    public SpriteCuller(int width, int height)
    {
        _width = width;
        _height = height;
    }

    /// <summary>
    /// whether all of the sprite is behind the camera. Only needs where the sprite is in the map,
    /// so it can run before the view to show is chosen. Wall and floor sprites have the same ends in every view.
    /// </summary>
    public static bool IsBehind(RenderableSprite sprite, in SpriteCamera camera)
    {
        if (sprite is RenderableFloorSprite floorSprite)
        {
            return camera.ToCamera(floorSprite.PointA).Y <= 0f && camera.ToCamera(floorSprite.PointB).Y <= 0f &&
                camera.ToCamera(floorSprite.PointC).Y <= 0f && camera.ToCamera(floorSprite.PointD).Y <= 0f;
        }

        if (sprite is RenderableWallSprite)
        {
            return camera.ToCamera(sprite.PointA).Y <= 0f && camera.ToCamera(sprite.PointB).Y <= 0f;
        }

        return camera.ToCamera(sprite.Location).Y <= 0f;
    }

    /// <summary>false for a sprite in camera space that is beside the view or facing away</summary>
    public static bool IsInView(RenderableSprite sprite, in SpriteFrame frame, in SpriteCamera camera)
    {
        (float x1, float y1) = frame.R1;
        (float x2, float y2) = frame.R2;

        if (sprite is RenderableFloorSprite)
        {
            (float x3, float y3) = frame.R3;
            (float x4, float y4) = frame.R4;

            return !((x1 < -y1 && x2 < -y2 && x3 < -y3 && x4 < -y4) || (x1 > y1 && x2 > y2 && x3 > y3 && x4 > y4));
        }

        if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
        {
            return false;
        }

        // backface culling. A mirror reverses the order of the ends, so the other side of the test is the back.
        return !(sprite is RenderableWallSprite wallSprite && wallSprite.TwoSided == false &&
            (camera.Mirrored ? (x2 * y1 < y2 * x1) : (x2 * y1 > y2 * x1)));
    }

    /// <summary>false for a projected sprite that covers no pixel of the screen</summary>
    public bool IsOnScreen(RenderableSprite sprite, in SpriteFrame frame)
    {
        if (!frame.IntersectsView)
        {
            return false;
        }

        if (!((0 <= frame.XLeft && frame.XLeft <= _width) || (0 <= frame.XRight && frame.XRight <= _width)))
        {
            return false;
        }

        // the rows of a floor sprite were clipped to the screen
        if (sprite is RenderableFloorSprite)
        {
            return true;
        }

        return frame.YLeftCeil != frame.YLeftFloor && frame.YRightCeil != frame.YRightFloor &&
            !(frame.YLeftFloor < 0 && frame.YRightFloor < 0) &&
            !(frame.YLeftCeil > _height && frame.YRightCeil > _height);
    }
}
