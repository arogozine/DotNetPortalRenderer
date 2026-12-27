using RenderingEngine.Rendering.Textures;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Runtime.Intrinsics.X86;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Skybox;

// AI Assisted
// skies of ceilings, floors and walls
internal sealed unsafe class SkyboxPass
{
    private readonly int _pixelWidth;
    private readonly void* _buffer;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly GameRules _rules;

    public SkyboxPass(FrameResources resources, GameRules rules)
    {
        _pixelWidth = resources.PixelWidth;
        _buffer = resources.Buffer;
        _textures = resources.Textures;
        _rules = rules;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    public void RenderSkyboxVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        GameTextureInfo textureInfo = state.CeilingTexture;
        GameTexture texture = textureInfo.Texture;

        ref readonly uint ceilingTextureRef = ref _textures.GetBinaryRef<uint>(texture, textureInfo.Palette, state.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;
        
        int* wallStartPtr = _rows.TopPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            _rules.RenderSkyboxShared(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                ceilingStartPtr, wallStartPtr,
                ceilingStartPtr, floorEndPtr,
                _pixelWidth,
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public void RenderSkyboxFloorVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        GameTextureInfo textureInfo = state.FloorTexture;
        GameTexture texture = textureInfo.Texture;

        ref readonly uint floorTextureRef = ref _textures.GetBinaryRef<uint>(texture, textureInfo.Palette, state.FloorShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;
        
        int* wallEndPtr = _rows.BottomPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (Sse.IsSupported)
            {
                Sse.Prefetch2(texturePtr);
            }

            _rules.RenderSkyboxShared(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderFloor,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                wallEndPtr, floorEndPtr,
                ceilingStartPtr, floorEndPtr,
                _pixelWidth,
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public void DrawBasicSkyboxWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        int* wallStartPtr = _rows.TopPtr;
        int* wallEndPtr = _rows.BottomPtr;

        MapWall wall = renderableWall.Wall;
        Debug.Assert(wall.MiddleTexture != null);
        DrawBasicSkyboxWall(in frame, renderableWall, wallStartPtr, wallEndPtr, wall.MiddleTexture, scratch);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<RenderColumnStatus> status = _window.Status;
        status[wallFromX..(wallToX + 1)].Fill(RenderColumnStatus.FinishedRendering);
    }

    public void DrawBasicSkyboxWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        int* wallStartPtr, int* wallEndPtr,
        GameTextureInfo wallTexture,
        ColumnScratch scratch)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        MapWall wall = renderableWall.Wall;
        short shade = wall.Shade ?? frame.Sectors.StateOf(wall.Sector).WallShade;
        ref readonly uint wallTextureRef = ref _textures.GetBinaryRef<uint>(wallTexture.Texture, wallTexture.Palette, shade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;

        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &wallTextureRef)
        {
            _rules.RenderSkyboxShared(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall,
                screenPtr, texturePtr, wallFromX, wallToX,
                wallStartPtr, wallEndPtr,
                ceilingStartPtr, floorEndPtr,
                _pixelWidth,
                wallTexture.Width, wallTexture.Height, scratch.RunsPtr);
        }
    }
}
