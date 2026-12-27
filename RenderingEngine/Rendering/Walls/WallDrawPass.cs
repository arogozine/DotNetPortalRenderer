using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Skybox;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
// draws solid and portal walls
internal sealed unsafe class WallDrawPass
{
    private readonly int _pixelWidth;
    private readonly void* _buffer;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly TexelColumns _texels;
    private readonly WallColumnMath _wallMath;
    private readonly SkyboxPass _skybox;

    public WallDrawPass(FrameResources resources, WallColumnMath wallMath, SkyboxPass skybox)
    {
        _pixelWidth = resources.PixelWidth;
        _buffer = resources.Buffer;
        _textures = resources.Textures;
        _wallMath = wallMath;
        _skybox = skybox;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
        _texels = resources.Columns.Texels;
    }

    /// <returns>whether the wall leads on: the sector behind it is seen, and is drawn at the next depth</returns>
    public bool DrawWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        MapWall wall = renderableWall.Wall;
        ref readonly SectorState sector = ref frame.Sectors.StateOf(wall.Sector);
        bool hasOpening = false;

        if (wall.IsPortal)
        {
            hasOpening = DrawPortalWall(in frame, renderableWall, in sector, scratch);
        }
        else
        {
            DrawBasicWall(in frame, renderableWall, in sector, scratch);
        }

        if (wall.IsOneWay)
        {
            DrawOneWayWall(renderableWall, in sector, scratch);
            return false;
        }

        return hasOpening;
    }

    private void DrawWallShared(
        RenderablePortalWall renderableWall,
        GameTextureInfo textureInfo,
        scoped Span<ushort> repeatedCount,
        short shade,
        int* topPtr,
        int* bottomPtr)
    {
        ref readonly uint wallTextureRef = ref _textures.GetBinaryRef<uint>(textureInfo.Texture, textureInfo.Palette, shade,
            SpanDrawer.ColumnTransform(textureInfo.RenderingOptions));

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (uint* wallTexturePtr = &wallTextureRef)
        fixed (ushort* repeatedCountPtr = &repeatedCount[0])
        {
            TexturedSpans spans = _texels.Spans(topPtr, bottomPtr, repeatedCountPtr, renderableWall.XLeft, renderableWall.XRight);

            SpanDrawer.DrawColumns<DrawSimplePixel>(in spans, wallTexturePtr, (uint*)_buffer, _pixelWidth,
                textureInfo.Height, !textureInfo.YUntiled);
        }
    }

    private void DrawBasicWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        in SectorState sector,
        ColumnScratch scratch)
    {
        // separate path for skybox rendering
        MapWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        Debug.Assert(textureInfo != null);

        if (textureInfo.RenderingOptions.IsSkybox)
        {
            _skybox.DrawBasicSkyboxWall(in frame, renderableWall, scratch);
            return;
        }

        // Precalculate render window and texture positions
        _wallMath.PrecalculateBasicWallDistance(renderableWall, in sector);

        ref RenderColumnStatus statusRef = ref *_window.StatusPtr;
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<ushort> repeatedCount = new(scratch.RunsPtr + wallFromX, wallToX - wallFromX + 1);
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

        int* topPtr = _rows.TopPtr;
        int* bottomPtr = _rows.BottomPtr;

        DrawWallShared(renderableWall, wall.MiddleTexture!, repeatedCount, wall.Shade ?? sector.WallShade, topPtr, bottomPtr);
    }

    /// <returns>whether the steps leave an opening to see through</returns>
    private bool DrawPortalWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        in SectorState sector,
        ColumnScratch scratch)
    {
        (bool renderLower, bool renderUpper, bool hasOpening) = _wallMath.CalculateCanRenderPortalWall(in frame.Sectors, renderableWall.Wall);

        _wallMath.CalculateWallClamp(renderableWall);
        _wallMath.CalculatePortalClamp(renderableWall);

        // ceiling and floor of the sector are the same
        // so no wall is drawn
        if (!renderLower && !renderUpper)
        {
            return true;
        }

        MapWall wall = renderableWall.Wall;

        if (renderLower)
        {
            GameTextureInfo lowerTexture = wall.LowerTexture!;

            if (lowerTexture.RenderingOptions.IsSkybox)
            {
                // the upper texture takes its positions from the distances
                if (renderUpper) { _wallMath.CalculateDistance(renderableWall); }
                DrawLowerSkyboxPortalWall(in frame, renderableWall, scratch);
            }
            else
            {
                _wallMath.CalculateLowerTextureYIncrement(renderableWall, lowerTexture, in frame.Sectors);
                _wallMath.CalculateTextureDistanceAndXPosition(renderableWall, lowerTexture);
                DrawLowerPortalWall(renderableWall, in sector, scratch);
            }
        }

        if (renderUpper)
        {
            GameTextureInfo upperTexture = wall.UpperTexture!;

            if (upperTexture.RenderingOptions.IsSkybox)
            {
                DrawUpperSkyboxPortalWall(in frame, renderableWall, scratch);
            }
            else
            {
                _wallMath.CalculateUpperTextureYIncrement(renderableWall, upperTexture, in sector, _rows.TopPtr);

                if (renderLower)
                {
                    _wallMath.CalculateTextureXPositionFromDistance(renderableWall, upperTexture);
                }
                else
                {
                    _wallMath.CalculateTextureDistanceAndXPosition(renderableWall, upperTexture);
                }

                DrawUpperPortalWall(renderableWall, in sector, scratch);
            }
        }


        // if sector height matches top or bottom offset only top or bottom texture was drawn
        // no middle texture is possible, thus we can treat this as basic wall
        return hasOpening;
    }

    // fills what the steps of a one-way wall leave open, and ends those columns
    private void DrawOneWayWall(
        RenderablePortalWall renderableWall,
        in SectorState sector,
        ColumnScratch scratch)
    {
        MapWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        _wallMath.CalculateUpperTextureYIncrement(renderableWall, textureInfo, in sector, _rows.PortalTopPtr);
        _wallMath.CalculateTextureDistanceAndXPosition(renderableWall, textureInfo);

        int* topPtr = _rows.PortalTopPtr;
        int* bottomPtr = _rows.PortalBottomPtr;

        Span<ushort> repeatedCount = _wallMath.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, textureInfo, repeatedCount, wall.Shade ?? sector.WallShade, topPtr, bottomPtr);

        int wallFromX = renderableWall.XLeft;
        _window.Status[wallFromX..(renderableWall.XRight + 1)]
            .Fill(RenderColumnStatus.FinishedRendering);
    }

    private void DrawUpperSkyboxPortalWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        int* wallStartClampedPtr = _rows.TopPtr;
        int* wallEndClampedPtr = _rows.PortalTopPtr;
        MapWall wall = renderableWall.Wall;

        Debug.Assert(wall.UpperTexture is not null);
        _skybox.DrawBasicSkyboxWall(in frame, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.UpperTexture, scratch);
    }

    private void DrawLowerSkyboxPortalWall(
            in FrameContext frame,
            RenderablePortalWall renderableWall,
            ColumnScratch scratch)
    {
        int* wallStartClampedPtr = _rows.PortalBottomPtr;
        int* wallEndClampedPtr = _rows.BottomPtr;
        MapWall wall = renderableWall.Wall;

        Debug.Assert(wall.LowerTexture is not null);
        _skybox.DrawBasicSkyboxWall(in frame, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.LowerTexture, scratch);
    }

    private void DrawUpperPortalWall(
        RenderablePortalWall renderableWall,
        in SectorState sector,
        ColumnScratch scratch)
    {
        MapWall wall = renderableWall.Wall;
        GameTextureInfo upperTexture = wall.UpperTexture!;

        Debug.Assert(upperTexture != null);

        int* topPtr = _rows.TopPtr;
        int* bottomPtr = _rows.PortalTopPtr;

        Span<ushort> repeatedCount = _wallMath.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, upperTexture, repeatedCount, wall.Shade ?? sector.WallShade, topPtr, bottomPtr);
    }

    private void DrawLowerPortalWall(
        RenderablePortalWall renderableWall,
        in SectorState sector,
        ColumnScratch scratch)
    {
        MapWall wall = renderableWall.Wall;
        GameTextureInfo lowerTexture = wall.LowerTexture!;

        Debug.Assert(lowerTexture != null);

        int* topPtr = _rows.PortalBottomPtr;
        int* bottomPtr = _rows.BottomPtr;

        Span<ushort> repeatedCount = _wallMath.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, lowerTexture, repeatedCount, wall.LowerShade ?? sector.WallShade, topPtr, bottomPtr);
    }
}
