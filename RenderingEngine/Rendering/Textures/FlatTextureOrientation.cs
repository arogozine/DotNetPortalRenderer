using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering.Textures;

// AI Assisted
// Build floor/ceiling texture orientation, derived once from build engine analysis.
//
// Build computes (u, v) = swap/flip(geometry) + panning, where flips negate the geometry but never the panning.
// The sampler here runs opposite to Build's (u, v) and the bitmap is the tile as stored, so an unflipped texture needs
// both bitmap flips and a Build flip removes one. The panning sign follows from that.
internal static class FlatTextureOrientation
{
    // Angle that makes the rotated x axis run along the wall and the rotated y axis perpendicular to it
    internal static float WallAlignmentAngle(float wallDx, float wallDy)
    {
        return MathF.Atan2(wallDx, wallDy) - MathF.PI * 0.5f;
    }

    // Returned offsets are in texels, in the convention of the renderer: before it exchanges them for SwapXY
    internal static (float XOffset, float YOffset, XyOpts Opts) ResolveBuild(
        TextureRenderingOptions options,
        float xPanTexels,
        float yPanTexels)
    {
        bool flipX = options.HasFlag(TextureRenderingOptions.FlipX);
        bool flipY = options.HasFlag(TextureRenderingOptions.FlipY);
        bool swapXY = options.HasFlag(TextureRenderingOptions.SwapXY);

        float xOffset = flipX ? xPanTexels : -xPanTexels;
        float yOffset = flipY ? yPanTexels : -yPanTexels;

        bool flipBitmapX = !flipX;
        bool flipBitmapY = !flipY;

        if (options.HasFlag(TextureRenderingOptions.AlignWithFirstWall))
        {
            // the aligned frame runs the sampler's first axis opposite to the world frame, whichever bitmap axis it lands on
            if (swapXY)
            {
                flipBitmapY = !flipBitmapY;
                yOffset = -yOffset;
            }
            else
            {
                flipBitmapX = !flipBitmapX;
                xOffset = -xOffset;
            }
        }

        XyOpts xyOpts = XyOpts.None;

        if (flipBitmapX)
        {
            xyOpts |= XyOpts.FlipX;
        }

        if (flipBitmapY)
        {
            xyOpts |= XyOpts.FlipY;
        }

        if (swapXY)
        {
            xyOpts |= XyOpts.SwapXY;
        }

        return (xOffset, yOffset, xyOpts);
    }
}
