using SoftwareRendererModels.Map;
using System.Numerics;
using Tooling;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// The tests for sprites that cannot be seen, from the cheapest to the one that needs projection.
/// AI Assisted.
/// </summary>
internal sealed class SpriteCuller
{
    private readonly int _height;
    private readonly ColumnRange _strip;

    /// <param name="strip">the columns that are drawn</param>
    public SpriteCuller(int height, ColumnRange strip)
    {
        _height = height;
        _strip = strip;
    }

    /// <summary>
    /// whether all of the sprite is behind the camera. Only needs where the sprite is in the map,
    /// so it can run before the view to show is chosen. Wall and floor sprites have the same ends in every view.
    /// </summary>
    public static bool IsBehind(in SpriteState state, in SpriteCamera camera)
    {
        if (state.Sprite is MapFloorSprite floorSprite)
        {
            Vector2 offset = state.Offset;

            return camera.ToCamera(floorSprite.PointA + offset).Y <= 0f && camera.ToCamera(floorSprite.PointB + offset).Y <= 0f &&
                camera.ToCamera(floorSprite.PointC + offset).Y <= 0f && camera.ToCamera(floorSprite.PointD + offset).Y <= 0f;
        }

        if (state.Sprite is MapWallSprite)
        {
            return camera.ToCamera(state.PointA).Y <= 0f && camera.ToCamera(state.PointB).Y <= 0f;
        }

        return camera.ToCamera(state.Location).Y <= 0f;
    }

    /// <summary>false for a sprite in camera space that is beside the view or facing away</summary>
    public static bool IsInView(in SpriteFrame frame, in SpriteCamera camera)
    {
        (float x1, float y1) = frame.R1;
        (float x2, float y2) = frame.R2;

        if (frame.Sprite is MapFloorSprite)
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
        return !(frame.Sprite is MapWallSprite { TwoSided: false } &&
            (camera.Mirrored ? (x2 * y1 < y2 * x1) : (x2 * y1 > y2 * x1)));
    }

    /// <summary>false for a projected sprite that covers no pixel of the strip</summary>
    public bool IsOnScreen(in SpriteFrame frame)
    {
        if (!frame.IntersectsView)
        {
            return false;
        }

        if (frame.XRight < _strip.From || frame.XLeft >= _strip.To)
        {
            return false;
        }

        // the rows of a floor sprite were clipped to the screen
        if (frame.Sprite is MapFloorSprite)
        {
            return true;
        }

        return frame.YLeftCeil != frame.YLeftFloor && frame.YRightCeil != frame.YRightFloor &&
            !(frame.YLeftFloor < 0 && frame.YRightFloor < 0) &&
            !(frame.YLeftCeil > _height && frame.YRightCeil > _height);
    }
}
