using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted: sprites and transparent walls, drawn back to front
internal sealed unsafe class SpritePass : RenderPass
{
    private Vector<float> _pxV;
    private Vector<float> _pyV;
    private Vector<float> _pSinV;
    private Vector<float> _pCosV;
    private readonly GameRules _rules;

    public SpritePass(FrameResources resources, GameRules rules) : base(resources)
    {
        _rules = rules;
    }

    public void BeginFrame(PlayerFrame player)
    {
        _pxV = Vector.Create(player.X);
        _pyV = Vector.Create(player.Y);
        _pSinV = Vector.Create(player.Sin);
        _pCosV = Vector.Create(player.Cos);

        FillDepthZero();
    }

    private void FillDepthZero()
    {
        Span<int> wallStart = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallStart)[..PixelWidth];
        Span<int> wallEnd = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallEnd)[..PixelWidth];
        Span<RenderColumnStatus> renderStatus = SpriteCacheMemoryPool.GetBucket<RenderColumnStatus>(SpriteCachePoolBucket.RenderStatus)[..PixelWidth];

        wallStart.Clear();
        wallEnd.Fill(PixelHeight - 1);
        renderStatus.Fill(RenderColumnStatus.NewRender);
    }

    public void CacheDepthAndStartEndBoundsForSpriteRendering(int depth)
    {
        int offset = depth * PixelWidth;

        ResizeCacheIfNeeded();

        Span<float> distance = SpriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance)[offset..];
        MemoryPool.GetBucket<float>(MemoryPoolBucket.Distance).CopyTo(distance);

        Span<RenderColumnStatus> renderStatus = SpriteCacheMemoryPool.GetBucket<RenderColumnStatus>(SpriteCachePoolBucket.RenderStatus)[offset..];
        MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus).CopyTo(renderStatus);

        offset += PixelWidth;

        Span<int> wallStart = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallStart)[offset..];
        Span<int> wallEnd = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallEnd)[offset..];

        MemoryPool.GetBucket<int>(MemoryPoolBucket.WallStartClamped).CopyTo(wallStart);
        MemoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped).CopyTo(wallEnd);

        Clamp(wallStart, wallEnd);

        return;

        void ResizeCacheIfNeeded()
        {
            int minSize = offset + PixelWidth << 1;

            if (SpriteCacheMemoryPool.GetBucketSize<float>() <= minSize)
            {
                SpriteCacheMemoryPool.ReAlloc(minSize);
            }
        }

        unsafe void Clamp(Span<int> wallStart, Span<int> wallEnd)
        {
            int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
            int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

            int start = 0;
            int length = PixelWidth;

            if (Vector.IsHardwareAccelerated && length > 128)
            {
                int rem = length % Vector<int>.Count;
                length -= rem;

                Vector<int> zero = Vector<int>.Zero;
                Vector<int> max = Vector.Create(PixelHeight - 1);
                Vector<int> ceilingStartV, floorEndV;
                Vector<int> wallStartV, wallEndV;

                for (int i = 0; i < length; i += Vector<int>.Count)
                {
                    ceilingStartV = Vector.LoadAlignedNonTemporal(&ceilingStartPtr[i]);
                    floorEndV = Vector.LoadAlignedNonTemporal(&floorEndPtr[i]);

                    ceilingStartV = Vector.ClampNative(ceilingStartV, zero, max);
                    floorEndV = Vector.ClampNative(floorEndV, zero, max);

                    wallStartV = Vector.LoadUnsafe(ref wallStart[i]);
                    wallStartV = Vector.ClampNative(wallStartV, ceilingStartV, floorEndV);
                    Vector.StoreUnsafe(wallStartV, ref wallStart[i]);

                    wallEndV = Vector.LoadUnsafe(ref wallEnd[i]);
                    wallEndV = Vector.ClampNative(wallEndV, ceilingStartV, floorEndV);
                    Vector.StoreUnsafe(wallEndV, ref wallEnd[i]);
                }

                start = length;
                length += rem;
            }

            for (int i = start; i < length; i++)
            {
                int ceilingStart = ceilingStartPtr[i];
                int floorEnd = floorEndPtr[i];

                ceilingStart = Math.Clamp(ceilingStart, 0, PixelHeight - 1);
                floorEnd = Math.Clamp(floorEnd, 0, PixelHeight - 1);

                wallStart[i] = Math.Clamp(wallStart[i], ceilingStart, floorEnd);
                wallEnd[i] = Math.Clamp(wallEnd[i], ceilingStart, floorEnd);
            }
        }
    }

    public void DrawTransparentWall(
        ReadOnlySpan<RenderableSector> sectors,
        RenderWindowWallSnapshot renderableWall)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;
        ref WallFrame wallFrame = ref Context.WallFrames.For(wall);
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ushort* repeatedCount = _rules.CalculateTransparentWall(sectors, renderableWall);

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount, wallToX - wallFromX + 1);

        RenderableSector sector = wall.Sector;

        DrawSpriteShared(sector, renderableWall.Wall.Shade, wallFrame.Flipped, repeatedCount, wallFromX, wallToX, false, textureInfo);
    }

    public void DrawSprite(
        PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors,
        RenderableSprite sprite,
        RenderWindowSpriteSnapshot renderableWall)
    {
        switch (sprite)
        {
            case RenderableWallSprite renderableWallSprite:
                DrawWallSprite(sectors, renderableWallSprite, renderableWall);
                break;
            case RenderableFloorSprite renderableFloorSprite:
                DrawFloorSprite(player, sectors, renderableFloorSprite, renderableWall);
                break;
            case RenderableBasicSprite renderableSprite:
                DrawSprite(sectors, renderableSprite, renderableWall);
                break;
        }
    }

    private unsafe void DrawSprite(ReadOnlySpan<RenderableSector> sectors, RenderableBasicSprite sprite, RenderWindowSpriteSnapshot renderableWall)
    {
        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

        int bufferOffset = PixelWidth * renderableWall.Depth;

        Span<float> distance = SpriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance)[bufferOffset..];
        Span<int> wallStartSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallStart)[bufferOffset..];
        Span<int> wallEndSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallEnd)[bufferOffset..];

        GameTextureInfo texture = frame.Texture;

        int width = PixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        float cameraWidthIncr = 2.0f / width * EngineConstants.CameraPlaneX;

        RenderableSector sector = sectors[sprite.SectorId];

        float rx1 = frame.R1.X;

        int spriteFromX = frame.XLeft;
        int spriteToX = frame.XRight;

        int spriteStartY = frame.YLeftCeil;
        int spriteEndY = frame.YLeftFloor;

        float fromToYDist = frame.DistanceMin;

        float cameraRay = -1f * EngineConstants.CameraPlaneX + cameraWidthIncr * spriteFromX;

        Debug.Assert(renderableWall.XLeft <= spriteFromX);

        float textureLen = texture.Width / frame.Length;
        int length = spriteToX - spriteFromX;

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr)
        {
            int ceilingStart = wallStartSpan[x];
            int floorEnd = wallEndSpan[x];

            if (floorEnd <= ceilingStart || distance[x] < fromToYDist)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int spriteStartY_Int = float.ConvertToIntegerNative<int>(spriteStartY);
            int spriteEndY_Int = float.ConvertToIntegerNative<int>(spriteEndY);
            int clampedFromY = Math.Clamp(spriteStartY_Int, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndY_Int, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            float distX = MathF.FusedMultiplyAdd(fromToYDist, cameraRay, -rx1);
            int textureXLocation = float.ConvertToIntegerNative<int>(MathF.Abs(distX) * textureLen);

            if (textureXLocation >= textureWidth)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int textureYIncr = (textureHeight << 16) / (spriteEndY_Int - spriteStartY_Int);
            textureXLocation *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartY_Int) * textureYIncr;

            portalFromClampedPtr[x] = (uint)clampedFromY;
            portalToClampedPtr[x] = (uint)clampedToY;

            textureXLocationPtr[x] = (uint)textureXLocation;
            textureYLocationPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            textureYIncrementPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        DrawSpriteShared(sector, sprite.Shade, frame.Flipped, repeatedCountPtr, spriteFromX, spriteToX, true, texture);
    }

    private unsafe void DrawWallSprite(ReadOnlySpan<RenderableSector> sectors, RenderableWallSprite sprite, RenderWindowSpriteSnapshot renderableWall)
    {
        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

        int bufferOffset = PixelWidth * renderableWall.Depth;

        Span<float> distance = SpriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance)[bufferOffset..];
        Span<int> wallStart = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallStart)[bufferOffset..];
        Span<int> wallEnd = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallEnd)[bufferOffset..];

        GameTextureInfo texture = frame.Texture;

        int width = PixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        RenderableSector sector = sectors[sprite.SectorId];

        int xLeft = frame.XLeft;
        int xRight = frame.XRight;

        int spriteFromX = xLeft;
        int spriteToX = xRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in frame, 0);
        float spriteStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float spriteEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        Debug.Assert(renderableWall.XLeft <= spriteFromX);

        int xOffset = 0;

        float xScale = texture.Width / frame.Length;

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(frame.R1, frame.R2, width, spriteFromX);

        int length = spriteToX - spriteFromX;

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr, spriteStartY += ceilDistIncr, spriteEndY += floorDistIncr)
        {
            int ceilingStart = wallStart[x];
            int floorEnd = wallEnd[x];

            if (floorEnd <= ceilingStart)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int spriteStartY_Int = float.ConvertToIntegerNative<int>(spriteStartY);
            int spriteEndY_Int = float.ConvertToIntegerNative<int>(spriteEndY);
            int clampedFromY = Math.Clamp(spriteStartY_Int, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndY_Int, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            (float textureXLocation, float fromToYdist) = WallProjection.CalculateDistance(frame.R1, cameraRay, t1, d2y, d2x);

            if (distance[x] < fromToYdist)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            textureXLocation = MathF.FusedMultiplyAdd(textureXLocation, xScale, xOffset);

            if (textureXLocation >= textureWidth)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int textureYIncr = (textureHeight << 16) / (spriteEndY_Int - spriteStartY_Int);
            int textureXPos = float.ConvertToIntegerNative<int>(textureXLocation);
            textureXPos *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartY_Int) * textureYIncr;

            portalFromClampedPtr[x] = (uint)clampedFromY;
            portalToClampedPtr[x] = (uint)clampedToY;

            textureXLocationPtr[x] = (uint)textureXPos;
            textureYLocationPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            textureYIncrementPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        DrawSpriteShared(sector, sprite.Shade, frame.Flipped, repeatedCountPtr, spriteFromX, spriteToX, false, texture);
    }

    private unsafe void DrawSpriteShared(
        RenderableSector sector,
        short? shade,
        bool flipped,
        ushort* repeatedCount,
        int spriteFromX, int spriteToX,
        bool renderHorizontally,
        GameTextureInfo texture
        )
    {
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        
        int textureHeight = texture.Height;

        uint* screenPtr = (uint*)Buffer;
        uint width = (uint)PixelWidth;

        bool isPowerOfTwo = SharedHelpers.IsPowerOfTwo(textureHeight);
        float alpha = Math.Clamp(texture.Alpha, 0f, 1f);

        fixed (uint* texturePtr = &GetTextureRef())
        {
            if (renderHorizontally)
            {
                if (alpha == 1f)
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawTransparentPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForOddTextures<DrawTransparentPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);

                    }
                }
                else
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawAlphaPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForOddTextures<DrawAlphaPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                }
            }
            else
            {
                if (alpha == 1f)
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawTransparentPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForUntiledTextures<DrawTransparentPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                }
                else
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawAlphaPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForUntiledTextures<DrawAlphaPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCount, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                }
            }
        }

        return;

        ref uint GetTextureRef()
        {
            bool flipY = texture.RenderingOptions.IsFlippedY;
            bool flipX = texture.RenderingOptions.IsFlippedX;

            var transform = TextureTransform.Rotated;

            if (flipY)
            {
                transform |= TextureTransform.FlippedY;
            }

            if (flipX)
            {
                transform |= TextureTransform.FlippedX;
            }

            if (flipped)
            {
                transform ^= TextureTransform.FlippedX;
            }

            return ref Textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, shade ?? sector.FloorShade,
                transform);
        }
    }

    private unsafe void DrawFloorSprite(
        PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors,
        RenderableFloorSprite sprite,
        RenderWindowSpriteSnapshot renderableWall)
    {
        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        ref FloorOutline outline = ref Context.SpriteFrames.Outline(sprite);
        RenderableSector sector = sectors[sprite.SectorId];

        (float xScale, float yScale) = frame.Texture.GetScale();
        (int from, int to) = (frame.XLeft, frame.XRight);

        float yFloor = sector.Floor - player.Z + sprite.Height;

        if (yFloor == 0f)
        {
            return;
        }

        int width = PixelWidth;

        Span<int> spriteWindowTop = MemoryPool.GetBucket<int>(MemoryPoolBucket.TextureXLocation)[..width];
        Span<int> spriteWindowBottom = MemoryPool.GetBucket<int>(MemoryPoolBucket.TextureYIncrement)[..width];

        int bufferOffset = PixelWidth * renderableWall.Depth;

        Span<float> distance = SpriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance)[bufferOffset..];
        Span<int> wallStartSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallStart)[bufferOffset..];
        Span<int> wallEndSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WallEnd)[bufferOffset..];

        spriteWindowTop[from..(to + 1)].Fill(int.MaxValue);
        spriteWindowBottom[from..(to + 1)].Fill(int.MinValue);

        GameTextureInfo texture = frame.Texture;
        bool translucent = texture.RenderingOptions.HasFlag(TextureRenderingOptions.Translucent);

        int textureWidth = texture.Width;

        ref uint floorTextureRef = ref Textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, sprite.Shade ?? sector.FloorShade,
            TextureTransform.Normal | TextureTransform.FlippedX);
        uint* screenPtr = (uint*)Buffer;

        Vector<float> yFloorV = Vector.Create(yFloor);
        int textureHeightMask = texture.Height - 1;
        int textureWidthMask = texture.Width - 1;
        int xOffset = -texture.XOffset;
        int yOffset = texture.YOffset;

        bool rotated = false;
        Unsafe.SkipInit(out Vector<float> rSinV);
        Unsafe.SkipInit(out Vector<float> rCosV);
        Unsafe.SkipInit(out Vector<float> alignXV);
        Unsafe.SkipInit(out Vector<float> alignYV);

        if (sprite.Angle != 0f)
        {
            (float rSin, float rCos) = MathF.SinCos(sprite.Angle + MathF.PI * 0.5f);
            rSinV = Vector.Create(rSin);
            rCosV = Vector.Create(rCos);

            (float aX, float aY) = frame.PointA;

            alignXV = Vector.Create(aX);
            alignYV = Vector.Create(aY);
            rotated = true;
        }

        PopulateFloorTextureBounds(spriteWindowTop, spriteWindowBottom, in outline);
        LimitToDepth(yFloorV, sprite, spriteWindowTop, spriteWindowBottom, distance);

        Vector<float> xScaleV = Vector.Create(1f / xScale);
        Vector<float> yScaleV = Vector.Create(1f / yScale);

        int length = to - from + 1;
        int* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalFromClamped);
        int* portalToClampedPtr = this.MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

        for (int x = from; x <= to; x++)
        {
            int wallStart = wallStartSpan[x];
            int wallEnd = wallEndSpan[x];

            if (wallEnd <= wallStart)
            {
                repeatedCountPtr[x - from] = 0;
                continue;
            }

            int spriteFromY = spriteWindowTop[x];
            int spriteToY = spriteWindowBottom[x];

            int clampedFromY = Math.Clamp(spriteFromY, wallStart, wallEnd);
            int clampedToY = Math.Clamp(spriteToY, wallStart, wallEnd);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - from] = 0;
                continue;
            }

            portalFromClampedPtr[x] = clampedFromY;
            portalToClampedPtr[x] = clampedToY;
            repeatedCountPtr[x - from] = (ushort)length;

            Debug.Assert(length > x - from);
            Debug.Assert(clampedFromY >= 0);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length);

        fixed (uint* texturePtr = &floorTextureRef)
        {
            float* incrCachePtr = MemoryPool.GetBucketPtr<float>(MemoryPoolBucket.CameraHeightToMapYPos);

            if (translucent)
            {
                ICoreRenderer<DrawAlphaPixel>.RenderFloorOrCeilingSprite(incrCachePtr, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    portalFromClampedPtr, portalToClampedPtr,
                    width,
                    yFloor, yOffset, xOffset, textureWidth,
                    textureHeightMask, textureWidthMask, rotated, rSinV, rCosV, alignXV, alignYV, xScaleV, yScaleV,
                    _pSinV, _pCosV, _pxV, _pyV);
            }
            else
            {
                ICoreRenderer<DrawTransparentPixel>.RenderFloorOrCeilingSprite(incrCachePtr, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    portalFromClampedPtr, portalToClampedPtr,
                    width,
                    yFloor, yOffset, xOffset, textureWidth,
                    textureHeightMask, textureWidthMask, rotated, rSinV, rCosV, alignXV, alignYV, xScaleV, yScaleV,
                    _pSinV, _pCosV, _pxV, _pyV);
            }
        }
    }

    private unsafe void LimitToDepth(
        Vector<float> yOffsetV,
        RenderableFloorSprite sprite,
        Span<int> spriteWindowTop,
        Span<int> spriteWindowBottom,
        ReadOnlySpan<float> depth)
    {
        float* incrVectorCache = MemoryPool.GetBucketPtr<float>(MemoryPoolBucket.CameraHeightToMapYPos);

        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);

        for (int x = frame.XLeft; x <= frame.XRight; x++)
        {
            int spriteFromY = spriteWindowTop[x];
            int spriteToY = spriteWindowBottom[x];

            if (spriteFromY >= spriteToY)
            {
                continue;
            }
            float depthAtX = depth[x];

            float yOffset = yOffsetV[0];
            float incrFromCache = *(incrVectorCache + spriteFromY);
            float incrToCache = *(incrVectorCache + spriteToY);
            float fromDepth = incrFromCache * yOffset;
            float toDepth = incrToCache * yOffset;

            while (fromDepth > depthAtX && spriteFromY < spriteToY)
            {
                spriteFromY++;
                incrFromCache = *(incrVectorCache + spriteFromY);
                fromDepth = incrFromCache * yOffset;
            }

            while (toDepth > depthAtX && spriteToY > spriteFromY)
            {
                spriteToY--;
                incrToCache = *(incrVectorCache + spriteToY);
                toDepth = incrToCache * yOffset;
            }

            spriteWindowTop[x] = spriteFromY;
            spriteWindowBottom[x] = spriteToY;
        }
    }

    // AI Assisted: per-column top and bottom of the projected, clipped floor polygon
    private void PopulateFloorTextureBounds(
        Span<int> spriteWindowTop,
        Span<int> spriteWindowBottom,
        in FloorOutline outline)
    {
        int count = outline.PointCount;

        Vector2 previous = outline.ScreenPoints[count - 1];

        for (int i = 0; i < count; i++)
        {
            Vector2 current = outline.ScreenPoints[i];

            (Vector2 left, Vector2 right) = previous.X <= current.X ? (previous, current) : (current, previous);
            previous = current;

            if (left.X == right.X)
            {
                continue;
            }

            int fromX = float.ConvertToIntegerNative<int>(MathF.Ceiling(left.X));
            int toX = float.ConvertToIntegerNative<int>(MathF.Floor(right.X));

            float slope = (right.Y - left.Y) / (right.X - left.X);
            float y = left.Y + (fromX - left.X) * slope;

            for (int x = fromX; x <= toX; x++, y += slope)
            {
                int row = float.ConvertToIntegerNative<int>(y);

                spriteWindowTop[x] = Math.Min(spriteWindowTop[x], row);
                spriteWindowBottom[x] = Math.Max(spriteWindowBottom[x], row);
            }
        }
    }
}
