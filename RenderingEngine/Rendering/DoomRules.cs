using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Walls;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering;

// AI Assisted
internal sealed unsafe class DoomRules : GameRules
{
    public DoomRules(FrameResources resources) : base(resources)
    {
    }

    public override (float xOffset, float yOffset, XyOpts Opts) DetermineOffsets(
        GameTextureInfo textureInfo)
    {
        XyOpts xyOpts = XyOpts.None;
        int xOffset = textureInfo.XOffset;
        int yOffset = textureInfo.YOffset;

        if (textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FlipX))
        {
            xyOpts |= XyOpts.FlipX;
        }

        if (textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FlipY))
        {
            xyOpts |= XyOpts.FlipY;
        }

        if (textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.SwapXY))
        {
            xyOpts |= XyOpts.SwapXY;
        }

        return (xOffset, yOffset, xyOpts);
    }

    public override TexturedSpans CalculateTransparentWall(
        in FrameContext frame,
        TransparentWall renderableWall,
        ushort* runsPtr)
    {
        int width = PixelWidth;

        int bufferOffset = PixelWidth * (renderableWall.Depth + 1);

        ReadOnlySpan<int> windowTop = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        ReadOnlySpan<int> windowBottom = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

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
        bool texHeightDivisible2 = SharedHelpers.IsPowerOfTwo(textureHeight);
        int textureWidthMask = textureHeight - 1;
        FastMod textureWidthMod = texHeightDivisible2 ? default : new(textureHeight);
        int textureHeightShifted = (int)texture.Height << 16;

        int xOffset = TextureMath.EnsureOffsetIsPositive(textureInfo.Width, textureInfo.XOffset);
        int yOffset = textureInfo.YOffset > sectorHeight ? textureInfo.YOffset - 65536 : textureInfo.YOffset;

        int* texelXPtr = Texels.TexelXPtr;
        uint* texelYPtr = (uint*)Texels.TexelYPtr;
        uint* texelYStepPtr = (uint*)Texels.TexelYStepPtr;

        int* spanTopPtr = Texels.SpanTopPtr;
        int* spanBottomPtr = Texels.SpanBottomPtr;
        ushort* repeatedCountPtr = runsPtr + wallFromX;

        int length = wallToX - wallFromX + 1;  // inclusive column count

        bool renderFromTop = textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FromTop);

        for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr, wallStartY += ceilDistIncr, wallEndY += floorDistIncr)
        {
            int floorEnd = windowBottom[x];
            int ceilingStart = windowTop[x];

            float distance = WallProjection.CalculateDistance(wallFrame.R1, cameraRay, t1, d2y, d2x);

            float pixelsPerUnit = (wallEndY - wallStartY) * oneOverSectorHeight;

            float floorPixelOffset = pixelsPerUnit * floorOffset;
            float ceilPixelOffset = pixelsPerUnit * ceilOffset;
            float portalFromY = wallStartY - ceilPixelOffset;
            float portalToY = wallEndY - floorPixelOffset;

            float textureStartY = renderFromTop ? portalFromY : (portalToY - texture.Height * pixelsPerUnit);
            float textureEndY = renderFromTop ? (portalFromY + texture.Height * pixelsPerUnit) : portalToY;

            if (yOffset != 0)
            {
                float yOffsetF = yOffset * pixelsPerUnit;

                if (yOffset > 0)
                {
                    textureStartY = renderFromTop ? textureStartY + yOffsetF : textureStartY - yOffsetF;
                    textureEndY = renderFromTop ? textureEndY + yOffsetF : textureEndY - yOffsetF;
                }
                else
                {
                    // TODO: same expression in true and false branch
                    textureStartY = renderFromTop ? textureStartY - yOffsetF : textureStartY - yOffsetF;
                    textureEndY = renderFromTop ? textureEndY - yOffsetF : textureEndY - yOffsetF;
                }
            }

            int textureStartYClamped = Math.Clamp(float.ConvertToIntegerNative<int>(textureStartY), ceilingStart, floorEnd);
            int textureEndYClamped = Math.Clamp(float.ConvertToIntegerNative<int>(textureEndY), ceilingStart, floorEnd);

            if (textureStartYClamped >= textureEndYClamped)
            {
                repeatedCountPtr[x - wallFromX] = 0;
                continue;
            }

            float offset = textureStartYClamped - textureStartY;

            float textureYIncr = sectorHeight / (wallEndY - wallStartY);
            int textureXPos = float.ConvertToIntegerNative<int>(distance) + xOffset;
            textureXPos = texHeightDivisible2 ? (textureXPos & textureWidthMask) : textureWidthMod.Remainder(textureXPos);
            textureXPos *= textureWidth;
            float textureYPos = MathF.FusedMultiplyAdd(textureYIncr, offset, textureWidth);

            textureYIncr *= (1 << 16);
            textureYPos *= (1 << 16);

            spanTopPtr[x] = textureStartYClamped;
            spanBottomPtr[x] = textureEndYClamped;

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
                CoreRendererForPowTextures<DrawSimplePixel>.RenderSkybox(frame.Eye.Angle, 4, repeatedCountPtr, ColumnAnglesPtr, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, width, textureWidth, yTextureIncr);
            }
            else
            {
                CoreRendererForOddTextures<DrawSimplePixel>.RenderSkybox(frame.Eye.Angle, 4, repeatedCountPtr, ColumnAnglesPtr, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, width, textureWidth, yTextureIncr);
            }
        }

        return;

        Span<ushort> CalculateRepeatedCount()
        {
            RenderColumnStatus* status = Window.StatusPtr;

            int length = sectorToX - sectorFromX + 1;  // inclusive column count

            Span<ushort> repeatedCount = new(runsPtr, length);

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
