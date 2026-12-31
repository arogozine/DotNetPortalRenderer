using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

// AI Assisted
internal sealed unsafe class BuildRules : GameRules
{
    public BuildRules(FrameResources resources) : base(resources)
    {
    }

    public override int SkyRepeatCount => 1;

    public override bool TransparentWallsTile => true;

    public override (float xOffset, float yOffset, XyOpts Opts) DetermineOffsets(
        GameTextureInfo textureInfo)
    {
        // panning is 1/256 of the tile and stays fractional until sampling
        float xPan = textureInfo.XPanning * textureInfo.Width / 256f;
        float yPan = textureInfo.YPanning * textureInfo.Height / 256f;

        (float xOffset, float yOffset, XyOpts xyOpts) = FlatTextureOrientation.ResolveBuild(textureInfo.RenderingOptions, xPan, yPan);

        if (textureInfo.XScale == 2 && textureInfo.YScale == 2)
        {
            xyOpts |= XyOpts.DoubleSize;
        }

        return (xOffset, yOffset, xyOpts);
    }

    public override TexturedSpans CalculateTransparentWall(
        in FrameContext frame,
        TransparentWall renderableWall,
        ushort* runsPtr)
    {
        int width = PixelWidth;

        LayerWindow window = SpriteCacheMemoryPool.LayerWindow(renderableWall.Depth, width);

        MapWall wall = renderableWall.Wall;
        ref readonly WallFrame wallFrame = ref WallFrames.For(wall);
        int wallFromXOffset = renderableWall.Offset;
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        (float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(wallFrame.R1, wallFrame.R2, width);

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in wallFrame);
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;
        // where the wall starts, which may be left of this fragment
        int originX = wallFromX - wallFromXOffset;

        (float sectorHeight, float ceilOffset, float floorOffset) = WallColumnMath.CalculatePortalOffsets(in frame.Sectors, renderableWall.Wall);
        float oneOverSectorHeight = 1f / sectorHeight;

        GameTextureInfo? textureInfo = wall.MiddleTexture;
        Debug.Assert(textureInfo != null);
        GameTexture texture = textureInfo.Texture;
        int textureWidth = texture.Height;
        int textureHeight = texture.Width;
        int textureHeightShifted = (int)texture.Height << 16;

        bool texHeightDivisible2 = SharedHelpers.IsPowerOfTwo(textureHeight);
        int textureWidthMask = textureHeight - 1;
        FastMod textureWidthMod = texHeightDivisible2 ? default : new(textureHeight);
        int xOffset = textureInfo.XOffset;
        int yOffset = textureInfo.YOffset;
        (float xScale, float yScale) = (textureInfo.XScale!.Value, textureInfo.YScale!.Value);
        yScale = sectorHeight * yScale;
        xScale = xScale / wallFrame.Length * texture.Width;

        var writer = new SpanWriter(in Texels, runsPtr + wallFromX, wallFromX, wallToX);

        // a flipped wall measures its texture from the other end
        Vector2 textureOrigin = textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.MirrorX) ? wallFrame.R2 : wallFrame.R1;

        for (int x = wallFromX; x <= wallToX; x++)
        {
            float cameraRay = WallProjection.CameraRayAt(x, cameraWidthIncr);
            float wallStartY = yPlaneInfo.WallStartY + ceilDistIncr * (x - originX);
            float wallEndY = yPlaneInfo.WallEndY + floorDistIncr * (x - originX);

            int floorEndY = window.Bottom[x];
            int ceilingStartY = window.Top[x];

            float distanceY = WallProjection.CalculateDistance(textureOrigin, cameraRay, t1, d2y, d2x);

            float pixelsPerUnit = (wallEndY - wallStartY) * oneOverSectorHeight;

            float floorPixelOffset = pixelsPerUnit * floorOffset;
            float ceilPixelOffset = pixelsPerUnit * ceilOffset;
            float textureFromY = wallStartY - ceilPixelOffset;
            float textureToY = wallEndY - floorPixelOffset;

            int clampedFromY = Math.Clamp(float.ConvertToIntegerNative<int>(textureFromY), ceilingStartY, floorEndY);
            int clampedToY = Math.Clamp(float.ConvertToIntegerNative<int>(textureToY), ceilingStartY, floorEndY);

            if (clampedFromY >= clampedToY)
            {
                writer.Skip(x);
                continue;
            }

            int textureXPos = float.ConvertToIntegerNative<int>(distanceY * xScale);
            textureXPos += xOffset;
            textureXPos = texHeightDivisible2 ? (textureXPos & textureWidthMask) : textureWidthMod.Remainder(textureXPos);
            textureXPos *= textureWidth;

            float textureYIncr = (textureWidth * yScale) / (wallEndY - wallStartY);
            float textureYPos = yOffset - textureYIncr * (wallStartY - clampedFromY);

            textureYIncr *= (1 << 16);
            textureYPos *= (1 << 16);

            writer.Set(x, clampedFromY, clampedToY, (uint)textureXPos,
                (uint)TextureMath.EnsureOffsetIsPositive(textureHeightShifted, float.ConvertToIntegerNative<int>(textureYPos)),
                float.ConvertToIntegerNative<uint>(textureYIncr));
        }

        return writer.Finish();
    }
}
