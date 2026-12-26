using RenderingEngine.Rendering.Skybox;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
// draws solid and portal walls
internal sealed unsafe class WallDrawPass : RenderPass
{
    private readonly WallPass _walls;
    private readonly SkyboxPass _skybox;

    public WallDrawPass(FrameResources resources, WallPass walls, SkyboxPass skybox) : base(resources)
    {
        _walls = walls;
        _skybox = skybox;
    }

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

    public bool DrawBasicWall(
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
            return _skybox.DrawBasicSkyboxWall(player, renderableWall, usePrimaryTempBuckets);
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

    public bool DrawPortalWall(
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
            return true;
        }

        RenderableWall wall = renderableWall.Wall;

        if (renderLower)
        {
            GameTextureInfo lowerTexture = wall.LowerTexture!;

            if (lowerTexture.RenderingOptions.IsSkybox)
            {
                // the upper texture takes its positions from the distances
                if (renderUpper) { _walls.CalculateDistance(renderableWall); }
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

    // fills what the steps of a one-way wall leave open, and ends those columns
    public void DrawOneWayWall(
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        _walls.CalculateUpperTextureYIncrement(renderableWall, textureInfo, MemoryPoolBucket.PortalFromClamped);
        _walls.CalculateTextureDistanceAndXPosition(renderableWall, textureInfo);

        uint* fromClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* toClamped = MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, fromClamped, toClamped, usePrimaryTempBuckets);

        DrawWallShared(renderableWall, textureInfo, repeatedCount, wall.Shade, fromClamped, toClamped);

        int wallFromX = renderableWall.XLeft;
        MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus)[wallFromX..(renderableWall.XRight + 1)]
            .Fill(RenderColumnStatus.FinishedRendering);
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
        _skybox.DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.UpperTexture, usePrimaryTempBuckets);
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
        _skybox.DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.LowerTexture, usePrimaryTempBuckets);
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
