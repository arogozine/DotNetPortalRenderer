using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Runtime.Intrinsics.X86;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Skybox;

// AI Assisted
// skies of ceilings, floors and walls
internal sealed unsafe class SkyboxPass : RenderPass
{
    private readonly GameRules _rules;

    public SkyboxPass(FrameResources resources, GameRules rules) : base(resources)
    {
        _rules = rules;
    }

    public void RenderSkyboxVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        bool temp2)
    {
        GameTextureInfo textureInfo = sector.CeilingTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint ceilingTextureRef = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            _rules.RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                ceilingStartPtr, wallStartPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                texture.Width, texture.Height, temp2 ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }

    public void RenderSkyboxFloorVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        bool temp2)
    {
        GameTextureInfo textureInfo = sector.FloorTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint floorTextureRef = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.FloorShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);
        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (Sse.IsSupported)
            {
                Sse.Prefetch2(texturePtr);
            }

            _rules.RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderFloor,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                wallEndPtr, floorEndPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                texture.Width, texture.Height, temp2 ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }

    public bool DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        bool usePrimaryTempBuckets)
    {
        int* wallStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* wallEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);

        RenderableWall wall = renderableWall.Wall;
        Debug.Assert(wall.MiddleTexture != null);
        DrawBasicSkyboxWall(player, renderableWall, wallStartPtr, wallEndPtr, wall.MiddleTexture, usePrimaryTempBuckets);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<RenderColumnStatus> status = MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        status[wallFromX..(wallToX + 1)].Fill(RenderColumnStatus.FinishedRendering);

        return true;
    }

    public void DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        int* wallStartPtr, int* wallEndPtr,
        GameTextureInfo wallTexture,
        bool usePrimaryTempBuckets)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ref uint wallTextureRef = ref Textures.GetBinaryRef<uint>(wallTexture.Texture, wallTexture.Palette, renderableWall.Wall.Shade ?? byte.MaxValue, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;

        int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        fixed (uint* texturePtr = &wallTextureRef)
        {
            _rules.RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall,
                screenPtr, texturePtr, wallFromX, wallToX,
                wallStartPtr, wallEndPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                wallTexture.Width, wallTexture.Height, usePrimaryTempBuckets ? MemoryPoolBucket.Temp2 : MemoryPoolBucket.Temp4);
        }
    }
}
