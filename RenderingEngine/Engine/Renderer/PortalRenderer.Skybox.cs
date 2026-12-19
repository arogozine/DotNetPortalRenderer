using RenderingEngine.Memory;
using Tooling;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Runtime.Intrinsics.X86;

namespace RenderingEngine.Engine.Renderer;

internal unsafe partial class PortalRenderer
{
    private void RenderSkyboxVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        bool temp2)
    {
        GameTextureInfo textureInfo = sector.CeilingTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint ceilingTexturePtr = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &ceilingTexturePtr)
        {
            RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                ceilingStartPtr, wallStartPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                texture.Width, texture.Height, temp2 ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }

    // AI Assisted: repeatedCountBucket lets floor rendering use Temp4 instead of Temp2 so it
    // can run concurrently with ceiling rendering without racing on the same buffer
    protected abstract void RenderSkyboxShared(PlayerFrame player,
        RenderColumnStatus renderColumnStatus,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFromX, int sectorToX,
        int* fromYPtr, int* toYPtr,
        int* ceilingStartPtr, int* floorEndPtr,
        int width,
        int textureWidth,
        int textureHeight,
        MemoryPoolBucket repeatedCountBucket);

    private void RenderSkyboxFloorVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        bool temp2)
    {
        GameTextureInfo textureInfo = sector.FloorTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint ceilingTexturePtr = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);
        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &ceilingTexturePtr)
        {
            Sse.Prefetch2(texturePtr);

            RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderFloor,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                wallEndPtr, floorEndPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                texture.Width, texture.Height, temp2 ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }

    private bool DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        int* wallStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* wallEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);

        RenderableWall wall = renderableWall.Wall;
        Debug.Assert(wall.MiddleTexture != null);
        DrawBasicSkyboxWall(player, renderableWall, wallStartPtr, wallEndPtr, wall.MiddleTexture, usePrimaryTempBuckets);

        // Set render status to finished
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<RenderColumnStatus> status = MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        status[wallFromX..(wallToX + 1)].Fill(RenderColumnStatus.FinishedRendering);

        return true;
    }

    private void DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        int* wallStartPtr, int* wallEndPtr,
        GameTextureInfo wallTexture,
        bool usePrimaryTempBuckets)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ref uint wallTextureUintPtr = ref Textures.GetBinaryRef<uint>(wallTexture.Texture, wallTexture.Palette, renderableWall.Wall.Shade ?? byte.MaxValue, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;

        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &wallTextureUintPtr)
        {
            RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall,
                screenPtr, texturePtr, wallFromX, wallToX,
                wallStartPtr, wallEndPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                wallTexture.Width, wallTexture.Height, usePrimaryTempBuckets ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }
}
