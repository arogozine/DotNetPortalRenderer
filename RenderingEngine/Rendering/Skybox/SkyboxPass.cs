using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Runtime.Intrinsics.X86;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Skybox;

// AI Assisted
// skies of ceilings, floors and walls
internal sealed unsafe class SkyboxPass : RenderPass
{
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly GameRules _rules;

    public SkyboxPass(FrameResources resources, GameRules rules) : base(resources)
    {
        _rules = rules;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    public void RenderSkyboxVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        GameTextureInfo textureInfo = sector.CeilingTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint ceilingTextureRef = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallStartPtr = _rows.TopPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            _rules.RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                ceilingStartPtr, wallStartPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public void RenderSkyboxFloorVector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        GameTextureInfo textureInfo = sector.FloorTexture;
        GameTexture texture = textureInfo.Texture;

        ref uint floorTextureRef = ref Textures.GetBinaryRef<uint>(texture, textureInfo.Palette, sector.FloorShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;
        
        int* wallEndPtr = _rows.BottomPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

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
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public bool DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        int* wallStartPtr = _rows.TopPtr;
        int* wallEndPtr = _rows.BottomPtr;

        RenderableWall wall = renderableWall.Wall;
        Debug.Assert(wall.MiddleTexture != null);
        DrawBasicSkyboxWall(player, renderableWall, wallStartPtr, wallEndPtr, wall.MiddleTexture, scratch);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<RenderColumnStatus> status = _window.Status;
        status[wallFromX..(wallToX + 1)].Fill(RenderColumnStatus.FinishedRendering);

        return true;
    }

    public void DrawBasicSkyboxWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        int* wallStartPtr, int* wallEndPtr,
        GameTextureInfo wallTexture,
        ColumnScratch scratch)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ref uint wallTextureRef = ref Textures.GetBinaryRef<uint>(wallTexture.Texture, wallTexture.Palette, renderableWall.Wall.Shade ?? byte.MaxValue, TextureTransform.Normal);

        uint* screenPtr = (uint*)Buffer;

        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &wallTextureRef)
        {
            _rules.RenderSkyboxShared(player, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall,
                screenPtr, texturePtr, wallFromX, wallToX,
                wallStartPtr, wallEndPtr,
                ceilingStartPtr, floorEndPtr,
                PixelWidth,
                wallTexture.Width, wallTexture.Height, scratch.RunsPtr);
        }
    }
}
