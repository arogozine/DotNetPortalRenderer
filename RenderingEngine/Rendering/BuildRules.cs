using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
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

        int offset = PixelWidth * renderableWall.Depth;

        ReadOnlySpan<int> windowTop = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[offset..];
        ReadOnlySpan<int> windowBottom = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[offset..];

        MapWall wall = renderableWall.Wall;
        ref readonly WallFrame wallFrame = ref WallFrames.For(wall);
        int wallFromXOffset = renderableWall.Offset;
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(wallFrame.R1, wallFrame.R2, width, wallFromX);

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in wallFrame, wallFromXOffset);
        float wallStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float wallEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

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

        int* texelXPtr = Texels.TexelXPtr;
        uint* texelYPtr = (uint*)Texels.TexelYPtr;
        uint* texelYStepPtr = (uint*)Texels.TexelYStepPtr;

        int* spanTopPtr = Texels.SpanTopPtr;
        int* spanBottomPtr = Texels.SpanBottomPtr;
        ushort* repeatedCountPtr = runsPtr + wallFromX;

        int length = wallToX - wallFromX + 1;  // inclusive column count

        // a flipped wall measures its texture from the other end
        Vector2 textureOrigin = textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.MirrorX) ? wallFrame.R2 : wallFrame.R1;

        for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr, wallStartY += ceilDistIncr, wallEndY += floorDistIncr)
        {
            int floorEndY = windowBottom[x];
            int ceilingStartY = windowTop[x];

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
                repeatedCountPtr[x - wallFromX] = 0;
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

            spanTopPtr[x] = clampedFromY;
            spanBottomPtr[x] = clampedToY;

            texelXPtr[x] = textureXPos;
            texelYPtr[x] = (uint)TextureMath.EnsureOffsetIsPositive(textureHeightShifted, float.ConvertToIntegerNative<int>(textureYPos));

            texelYStepPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - wallFromX] = (ushort)length;
        }

        return Texels.Spans(spanTopPtr, spanBottomPtr, repeatedCountPtr, wallFromX, wallToX);
    }

    public override void RenderSkyboxShared(in FrameContext frame,
        RenderColumnStatus renderColumnStatus,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFromX, int sectorToX,
        int* fromYPtr, int* toYPtr,
        int* ceilingStartPtr, int* floorEndPtr,
        int width,
        int textureWidth,
        int textureHeight,
        ushort* runsPtr)
    {
        float yTextureIncr = ((float)textureHeight) / PixelHeight;

        Span<ushort> repeatedCount = CalculateRepeatedCount();
        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        bool isPowerOfTwo = SharedHelpers.IsPowerOfTwo(textureHeight);

        fixed (ushort* repeatedCountPtr = &repeatedCount[0])
        {

            if (isPowerOfTwo)
            {
                CoreRendererForPowTextures<DrawSimplePixel>.RenderSkybox(frame.Eye.Angle, 1, repeatedCountPtr, ColumnAnglesPtr, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, width, textureWidth, yTextureIncr);
            }
            else
            {
                CoreRendererForOddTextures<DrawSimplePixel>.RenderSkybox(frame.Eye.Angle, 1, repeatedCountPtr, ColumnAnglesPtr, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, width, textureWidth, yTextureIncr);
            }
        }

        return;

        Span<ushort> CalculateRepeatedCount()
        {
            RenderColumnStatus* status = Window.StatusPtr;

            int length = sectorToX - sectorFromX + 1;  // inclusive column count

            Span<ushort> repeatedCount = new(runsPtr + sectorFromX, length);

            for (int x = sectorFromX; x <= sectorToX; x++)
            {
                RenderColumnStatus columnStatus = status[x];

                if (!columnStatus.HasFlag(renderColumnStatus))
                {
                    repeatedCount[x - sectorFromX] = 0;
                    continue;
                }

                repeatedCount[x - sectorFromX] = (ushort)length;
            }

            return repeatedCount;
        }
    }
}
