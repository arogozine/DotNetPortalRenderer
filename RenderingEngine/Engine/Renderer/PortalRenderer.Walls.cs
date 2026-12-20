using RenderingEngine.Engine.Renderer.CoreRenderingMethods;
using RenderingEngine.Memory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Engine.Renderer;

internal unsafe partial class PortalRenderer
{
    protected abstract ushort* CalculateTransparentWall(
        ReadOnlySpan<RenderableSector> sectors,
        RenderWindowWallSnapshot renderableWall);

    private void DrawWallShared(
        RenderablePortalWall renderableWall,
        GameTextureInfo textureInfo,
        scoped Span<ushort> repeatedCount,
        short? shade,
        uint* fromYClamped,
        uint* toYClamped)
    {
        bool flipY = textureInfo.RenderingOptions.IsFlippedY;
        bool flipX = textureInfo.RenderingOptions.IsFlippedX;

        int width = PixelWidth;
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        uint* screenPtr = (uint*)Buffer;

        var transform = TextureTransform.Rotated;

        if (flipY)
        {
            transform |= TextureTransform.FlippedY;
        }

        if (flipX)
        {
            transform |= TextureTransform.FlippedX;
        }

        uint* textureYPosPtr = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureXLocation = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYIncrementPtr = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);

        ref uint wallTextureRef = ref Textures.GetBinaryRef<uint>(textureInfo.Texture, textureInfo.Palette, shade ?? default, transform);
        int textureWidth = textureInfo.Height;

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        bool isPowerOfTwo = SharedHelpers.IsPowerOfTwo(textureInfo.Height);

        fixed (uint* wallTexturePtr = &wallTextureRef)
        fixed (ushort* repeatedCountPtr = &repeatedCount[0])
        {
            if (isPowerOfTwo)
            {
                CoreRendererForPowTextures<DrawSimplePixel>.RenderWall(wallFromX, wallToX, (uint)width, textureWidth, repeatedCountPtr,
                    wallTexturePtr, screenPtr,
                    fromYClamped, toYClamped, textureXLocation, textureYPosPtr, textureYIncrementPtr);
            }
            else if (textureInfo.YUntiled)
            {
                CoreRendererForUntiledTextures<DrawSimplePixel>.RenderWall(wallFromX, wallToX, (uint)width, textureWidth, repeatedCountPtr,
                    wallTexturePtr, screenPtr,
                    fromYClamped, toYClamped, textureXLocation, textureYPosPtr, textureYIncrementPtr);
            }
            else
            {
                CoreRendererForOddTextures<DrawSimplePixel>.RenderWall(wallFromX, wallToX, (uint)width, textureWidth, repeatedCountPtr,
                    wallTexturePtr, screenPtr,
                    fromYClamped, toYClamped, textureXLocation, textureYPosPtr, textureYIncrementPtr);
            }
        }
    }

    private bool DrawBasicWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        // separate path for skybox rendering
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        Debug.Assert(textureInfo != null);

        if (textureInfo.RenderingOptions.IsSkybox)
        {
            _walls.CalculateDistance(renderableWall);
            return DrawBasicSkyboxWall(player, renderableWall, usePrimaryTempBuckets);
        }

        // Precalculate render window and texture positions
        _walls.PrecalculateBasicWallDistance(renderableWall);

        ref RenderColumnStatus statusRef = ref MemoryPool.GetBucketRef<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<ushort> repeatedCount = MemoryPool.GetBucket<ushort>(usePrimaryTempBuckets ? MemoryPoolBucket.Temp : MemoryPoolBucket.Temp3)[wallFromX..(wallToX + 1)];
        repeatedCount.Fill((ushort)repeatedCount.Length);

        // Set the X position as "FinishedRendering" for this wall
        // and determines where there repeat count is 0 (nothing to draw)
        statusRef = ref Unsafe.Add(ref statusRef, wallFromX);

        for (int x = wallFromX; x <= wallToX; x++)
        {
            if (!statusRef.WallRenderable)
            {
                repeatedCount[x - wallFromX] = 0;
            }

            statusRef = RenderColumnStatus.FinishedRendering;
            statusRef = ref Unsafe.Add(ref statusRef, 1);
        }

        uint* wallStartClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.WallStartClamped);
        uint* wallEndClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.WallEndClamped);

        DrawWallShared(renderableWall, wall.MiddleTexture!, repeatedCount, wall.Shade, wallStartClamped, wallEndClamped);

        return true;
    }

    private void DrawTransparentWall(
        ReadOnlySpan<RenderableSector> sectors,
        RenderWindowWallSnapshot renderableWall)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;
        ref WallFrame wallFrame = ref Context.WallFrames.For(wall);
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ushort* repeatedCount = CalculateTransparentWall(sectors, renderableWall);

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount, wallToX - wallFromX + 1);

        RenderableSector sector = wall.Sector;

        DrawSpriteShared(sector, renderableWall.Wall.Shade, wallFrame.Flipped, repeatedCount, wallFromX, wallToX, false, textureInfo);
    }

    private bool DrawPortalWall(
        PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors,
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        (bool renderLower, bool renderUpper, bool basicWall) = _walls.CalculateCanRenderPortalWall(sectors, renderableWall.Wall);

        _walls.CalculateWallClamp(renderableWall);
        _walls.CalculatePortalClamp(renderableWall);

        // ceiling and floor of the sector are the same
        // so no wall is drawn
        if (!renderLower && !renderUpper)
        {
            _walls.CalculateDistance(renderableWall);
            return true;
        }

        RenderableWall wall = renderableWall.Wall;

        if (renderLower)
        {
            GameTextureInfo lowerTexture = wall.LowerTexture!;

            if (lowerTexture.RenderingOptions.IsSkybox)
            {
                _walls.CalculateDistance(renderableWall);
                DrawLowerSkyboxPortalWall(player, renderableWall, usePrimaryTempBuckets);
            }
            else
            {
                _walls.CalculateLowerTextureYIncrement(renderableWall, lowerTexture, sectors);
                _walls.CalculateTextureDistanceAndXPosition(renderableWall, lowerTexture);
                DrawLowerPortalWall(renderableWall, usePrimaryTempBuckets);
            }
        }

        if (renderUpper)
        {
            GameTextureInfo upperTexture = wall.UpperTexture!;

            if (upperTexture.RenderingOptions.IsSkybox)
            {
                if (!renderLower) { _walls.CalculateDistance(renderableWall); }
                DrawUpperSkyboxPortalWall(player, renderableWall, usePrimaryTempBuckets);
            }
            else
            {
                _walls.CalculateUpperTextureYIncrement(renderableWall, upperTexture);

                if (renderLower)
                {
                    _walls.CalculateTextureXPositionFromDistance(renderableWall, upperTexture);
                }
                else
                {
                    _walls.CalculateTextureDistanceAndXPosition(renderableWall, upperTexture);
                }

                DrawUpperPortalWall(renderableWall, usePrimaryTempBuckets);
            }
        }


        // if sector height matches top or bottom offset only top or bottom texture was drawn
        // no middle texture is possible, thus we can treat this as basic wall
        return basicWall;
    }

    private void DrawUpperSkyboxPortalWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        int* wallStartClampedPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* wallEndClampedPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalFromClamped);
        RenderableWall wall = renderableWall.Wall;

        Debug.Assert(wall.UpperTexture is not null);
        DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.UpperTexture, usePrimaryTempBuckets);
    }

    private void DrawLowerSkyboxPortalWall(
            PlayerFrame player,
            RenderablePortalWall renderableWall,
            bool usePrimaryTempBuckets)
    {
        int* wallStartClampedPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);
        int* wallEndClampedPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);
        RenderableWall wall = renderableWall.Wall;

        Debug.Assert(wall.LowerTexture is not null);
        DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.LowerTexture, usePrimaryTempBuckets);
    }

    private void DrawUpperPortalWall(
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo upperTexture = wall.UpperTexture!;

        Debug.Assert(upperTexture != null);

        uint* wallStartClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.WallStartClamped);
        uint* wallEndClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, wallStartClamped, wallEndClamped, usePrimaryTempBuckets);

        DrawWallShared(renderableWall, upperTexture, repeatedCount, wall.Shade, wallStartClamped, wallEndClamped);
    }

    private void DrawLowerPortalWall(
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo lowerTexture = wall.LowerTexture!;

        Debug.Assert(lowerTexture != null);

        uint* wallStartClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        uint* wallEndClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.WallEndClamped);

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, wallStartClamped, wallEndClamped, usePrimaryTempBuckets);

        DrawWallShared(renderableWall, lowerTexture, repeatedCount, wall.LowerShade, wallStartClamped, wallEndClamped);
    }
}