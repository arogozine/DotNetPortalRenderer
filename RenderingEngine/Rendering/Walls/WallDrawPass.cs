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
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly TexelColumns _texels;
    private readonly WallPass _walls;
    private readonly SkyboxPass _skybox;

    public WallDrawPass(FrameResources resources, WallPass walls, SkyboxPass skybox) : base(resources)
    {
        _walls = walls;
        _skybox = skybox;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
        _texels = resources.Columns.Texels;
    }

    private void DrawWallShared(
        RenderablePortalWall renderableWall,
        GameTextureInfo textureInfo,
        scoped Span<ushort> repeatedCount,
        short? shade,
        int* topPtr,
        int* bottomPtr)
    {
        ref uint wallTextureRef = ref Textures.GetBinaryRef<uint>(textureInfo.Texture, textureInfo.Palette, shade ?? default,
            SpanDrawer.ColumnTransform(textureInfo.RenderingOptions));

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (uint* wallTexturePtr = &wallTextureRef)
        fixed (ushort* repeatedCountPtr = &repeatedCount[0])
        {
            TexturedSpans spans = _texels.Spans(topPtr, bottomPtr, repeatedCountPtr, renderableWall.XLeft, renderableWall.XRight);

            SpanDrawer.DrawColumns<DrawSimplePixel>(in spans, wallTexturePtr, (uint*)Buffer, PixelWidth,
                textureInfo.Height, !textureInfo.YUntiled);
        }
    }

    public bool DrawBasicWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        // separate path for skybox rendering
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        Debug.Assert(textureInfo != null);

        if (textureInfo.RenderingOptions.IsSkybox)
        {
            return _skybox.DrawBasicSkyboxWall(player, renderableWall, scratch);
        }

        // Precalculate render window and texture positions
        _walls.PrecalculateBasicWallDistance(renderableWall);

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

        DrawWallShared(renderableWall, wall.MiddleTexture!, repeatedCount, wall.Shade, topPtr, bottomPtr);

        return true;
    }

    public bool DrawPortalWall(
        PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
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
                DrawLowerSkyboxPortalWall(player, renderableWall, scratch);
            }
            else
            {
                _walls.CalculateLowerTextureYIncrement(renderableWall, lowerTexture, sectors);
                _walls.CalculateTextureDistanceAndXPosition(renderableWall, lowerTexture);
                DrawLowerPortalWall(renderableWall, scratch);
            }
        }

        if (renderUpper)
        {
            GameTextureInfo upperTexture = wall.UpperTexture!;

            if (upperTexture.RenderingOptions.IsSkybox)
            {
                DrawUpperSkyboxPortalWall(player, renderableWall, scratch);
            }
            else
            {
                _walls.CalculateUpperTextureYIncrement(renderableWall, upperTexture, _rows.TopPtr);

                if (renderLower)
                {
                    _walls.CalculateTextureXPositionFromDistance(renderableWall, upperTexture);
                }
                else
                {
                    _walls.CalculateTextureDistanceAndXPosition(renderableWall, upperTexture);
                }

                DrawUpperPortalWall(renderableWall, scratch);
            }
        }


        // if sector height matches top or bottom offset only top or bottom texture was drawn
        // no middle texture is possible, thus we can treat this as basic wall
        return basicWall;
    }

    // fills what the steps of a one-way wall leave open, and ends those columns
    public void DrawOneWayWall(
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        _walls.CalculateUpperTextureYIncrement(renderableWall, textureInfo, _rows.PortalTopPtr);
        _walls.CalculateTextureDistanceAndXPosition(renderableWall, textureInfo);

        int* topPtr = _rows.PortalTopPtr;
        int* bottomPtr = _rows.PortalBottomPtr;

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, textureInfo, repeatedCount, wall.Shade, topPtr, bottomPtr);

        int wallFromX = renderableWall.XLeft;
        _window.Status[wallFromX..(renderableWall.XRight + 1)]
            .Fill(RenderColumnStatus.FinishedRendering);
    }

    private void DrawUpperSkyboxPortalWall(
        PlayerFrame player,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        int* wallStartClampedPtr = _rows.TopPtr;
        int* wallEndClampedPtr = _rows.PortalTopPtr;
        RenderableWall wall = renderableWall.Wall;

        Debug.Assert(wall.UpperTexture is not null);
        _skybox.DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.UpperTexture, scratch);
    }

    private void DrawLowerSkyboxPortalWall(
            PlayerFrame player,
            RenderablePortalWall renderableWall,
            ColumnScratch scratch)
    {
        int* wallStartClampedPtr = _rows.PortalBottomPtr;
        int* wallEndClampedPtr = _rows.BottomPtr;
        RenderableWall wall = renderableWall.Wall;

        Debug.Assert(wall.LowerTexture is not null);
        _skybox.DrawBasicSkyboxWall(player, renderableWall, wallStartClampedPtr, wallEndClampedPtr, wall.LowerTexture, scratch);
    }

    private void DrawUpperPortalWall(
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo upperTexture = wall.UpperTexture!;

        Debug.Assert(upperTexture != null);

        int* topPtr = _rows.TopPtr;
        int* bottomPtr = _rows.PortalTopPtr;

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, upperTexture, repeatedCount, wall.Shade, topPtr, bottomPtr);
    }

    private void DrawLowerPortalWall(
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo lowerTexture = wall.LowerTexture!;

        Debug.Assert(lowerTexture != null);

        int* topPtr = _rows.PortalBottomPtr;
        int* bottomPtr = _rows.BottomPtr;

        Span<ushort> repeatedCount = _walls.DetermineMaxHorizontalRenderingDistance(renderableWall, topPtr, bottomPtr, scratch.RunsPtr);

        DrawWallShared(renderableWall, lowerTexture, repeatedCount, wall.LowerShade, topPtr, bottomPtr);
    }
}
