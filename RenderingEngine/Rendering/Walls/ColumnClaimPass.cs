using RenderingEngine.Rendering.Memory;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Tooling;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// decides which columns of a sector's window each wall claims. Safe to call from both render threads.
/// </summary>
internal sealed class ColumnClaimPass
{
    private readonly int _pixelWidth;
    private readonly ColumnRange _strip;
    private readonly WallFrameBuffer _wallFrames;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;

    public ColumnClaimPass(FrameResources resources)
    {
        _pixelWidth = resources.PixelWidth;
        _strip = resources.Strip;
        _wallFrames = resources.WallFrames;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    public (RenderColumnStatus Status, int SectorFromX, int SectorToX) CalculateSectorWindow(
        in FrameContext frame,
        NeighborsToRender sectorInfo,
        MapSector sector,
        List<RenderablePortalWall> renderableWalls,
        DynamicObjectPool<RenderablePortalWall> portalWalls,
        scoped ReadOnlySpan<MapWall> walls)
    {
        renderableWalls.Clear();

        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);

        if (state.Floor == state.Ceiling)
        {
            return default;
        }

        RenderColumnStatus sectorStatus = default;

        int sectorFromX, sectorToX;

        if (sectorInfo.RenderableWall is { } renderableWall)
        {
            sectorFromX = renderableWall.XLeft;
            sectorToX = Math.Min(renderableWall.XRight, _pixelWidth - 1);

            if (sectorFromX > sectorToX)
            {
                return default;
            }
        }
        else
        {
            // first sector
            (sectorFromX, sectorToX) = (_strip.From, _strip.To - 1);

            if (sectorFromX > sectorToX)
            {
                return default;
            }
        }

        for (int s = 0; s < walls.Length; s++)
        {
            MapWall wall = walls[s];

            RenderColumnStatus status = ClaimWallColumns(wall, in state, in frame.Sectors, sectorFromX, sectorToX, renderableWalls, portalWalls);
            sectorStatus |= status;
        }

        return (sectorStatus & RenderColumnStatus.NewRender, sectorFromX, sectorToX);
    }

    private RenderColumnStatus ClaimWallColumns(
        MapWall wall,
        in SectorState sector,
        in SectorTable sectors,
        int sectorFromX, int sectorToX,
        List<RenderablePortalWall> renderableWalls,
        DynamicObjectPool<RenderablePortalWall> portalWalls)
    {
        ref readonly WallFrame wallFrame = ref _wallFrames.For(wall);
        int wallXLeft = wallFrame.XLeft;
        Debug.Assert(wall is not null);

        Span<RenderColumnStatus> renderStatus = _window.Status;

        (bool canRender, int wallFromX, int wallToX) = FindUnclaimedColumns(renderStatus, sectorFromX, sectorToX, wall);
        
        if (!canRender)
        {
            // don't render this wall, as it's not within the window or is fully obscured by other walls
            return default;
        }
        
        Span<int> wallStartClamped = _rows.Top;
        Span<int> wallEndClamped = _rows.Bottom;

        Span<int> openingBottom = _rows.OpeningBottom;
        Span<int> portalFromClamped = _rows.PortalTop;
        Span<int> portalToClamped = _rows.PortalBottom;


        Span<int> ceilingStart = _window.CeilingStart;
        Span<int> floorEnd = _window.FloorEnd;
        
        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo2(in sectors, wall, in wallFrame);
        WallEdges edges = new(in yPlaneInfo);

        Debug.Assert(wall.IsPortal ? wall.Neighbor != null : wall.Neighbor == null);

        bool sloped = wall.IsPortal && (sector.Settings.Sloped || sectors.StateBehind(wall).Settings.Sloped);

        // minor performance hack
        bool upperWallIsSkybox = sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox) &&
            !wall.IsPortal && wall.MiddleTexture?.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox) == true;

        if (wallToX < wallFromX)
        {
            return default;
        }

        RenderColumnStatus wallStatus = default;
        // every run of unclaimed columns becomes its own fragment, however narrow,
        // so a claimed column is always drawn
        RenderColumnStatus status = default;
        int runStart = -1;

        (float sectorHeight, float ceilOffset, float floorOffset) = wall.IsPortal
            ? WallColumnMath.CalculatePortalOffsets(in sectors, wall)
            : default;
        float oneOverSectorHeight = 1f / sectorHeight;

        for (int x = wallFromX; x <= wallToX; x++)
        {
            RenderColumnStatus columnStatus = renderStatus[x];

            // we already have a different wall rendering in front of this one
            if (columnStatus.IsCalculated || columnStatus.IsFinished)
            {
                if (runStart >= 0)
                {
                    AddFragment(runStart, x - 1);
                    runStart = -1;
                }

                continue;
            }

            if (runStart < 0)
            {
                runStart = x;
            }

            edges.MoveTo(x - wallXLeft, sloped);

            if (sloped || wall.IsPortal)
            {
                float pixelsPerHeight = (edges.EndY - edges.StartY) * oneOverSectorHeight;

                float ceilPixelOffset = pixelsPerHeight * ceilOffset;
                float floorPixelOffset = pixelsPerHeight * floorOffset;
                float portalToY = edges.EndY - floorPixelOffset;
                float portalFromY = edges.StartY - ceilPixelOffset;

                portalFromClamped[x] = float.ConvertToIntegerNative<int>(portalFromY);
                openingBottom[x] = portalToClamped[x] = float.ConvertToIntegerNative<int>(portalToY);

                if (sloped)
                {
                    portalFromClamped[x] = float.ConvertToIntegerNative<int>(edges.PortalStartY);
                    portalToClamped[x] = float.ConvertToIntegerNative<int>(edges.PortalEndY);
                }
            }

            int wallStartYClampedInt = float.ConvertToIntegerNative<int>(edges.StartYSloped);
            int wallEndYClampedInt = float.ConvertToIntegerNative<int>(edges.EndYSloped);

            wallStartClamped[x] = upperWallIsSkybox ? wallEndYClampedInt : wallStartYClampedInt;
            wallEndClamped[x] = wallEndYClampedInt;

            status |= WallColumnMath.RecalculateRenderWindow(x, true, renderStatus, ceilingStart, floorEnd, wallStartClamped, wallEndClamped);
        }

        if (runStart >= 0)
        {
            AddFragment(runStart, wallToX);
        }

        return wallStatus;

        void AddFragment(int fromX, int toX)
        {
            RenderablePortalWall rw = portalWalls.GetOrCreate();
            rw.Initialize(wall, fromX, toX, fromX - wallXLeft, status);
            renderableWalls.Add(rw);

            wallStatus |= status;
            status = default;
        }
    }

    private (bool CanRender, int WallFromX, int WallToX) FindUnclaimedColumns(
        scoped ReadOnlySpan<RenderColumnStatus> status,
        int sectorFromX, int sectorToX,
        MapWall wall)
    {
        ref readonly WallFrame wallFrame = ref _wallFrames.For(wall);
        // clamp to sector window
        int wallFromX = Math.Max(sectorFromX, wallFrame.XLeft);
        int wallToX = Math.Min(sectorToX, wallFrame.XRight);

        int i, j;

        for (i = wallFromX; i <= wallToX; i++)
        {
            RenderColumnStatus columnStatus = status[i];

            if (!columnStatus.IsFinished && !columnStatus.IsCalculated)
            {
                break;
            }
        }

        for (j = wallToX; j >= wallFromX; j--)
        {
            RenderColumnStatus columnStatus = status[j];

            if (!columnStatus.IsFinished && !columnStatus.IsCalculated)
            {
                break;
            }
        }

        (wallFromX, wallToX) = (i, j);

        // wall has been rendered over for this sector
        return (wallFromX <= wallToX, wallFromX, wallToX);
    }

    // AI Assisted
    // the edges of one wall at a column. They are computed from the column, counted from the wall's left end,
    // rather than added up, so they do not depend on where drawing starts.
    private struct WallEdges
    {
        public float StartY;
        public float EndY;
        public float StartYSloped;
        public float EndYSloped;

        // only set for sloped portals
        public float PortalStartY;
        public float PortalEndY;

        private readonly float _start;
        private readonly float _end;
        private readonly float _startSloped;
        private readonly float _endSloped;
        private readonly float _portalStart;
        private readonly float _portalEnd;

        private readonly float _startIncr;
        private readonly float _endIncr;
        private readonly float _startSlopedIncr;
        private readonly float _endSlopedIncr;
        private readonly float _portalStartIncr;
        private readonly float _portalEndIncr;

        public WallEdges(scoped in RenderablePlaneInfo plane)
        {
            _start = plane.WallStartY;
            _end = plane.WallEndY;
            _startSloped = plane.WallStartYSloped;
            _endSloped = plane.WallEndYSloped;
            _portalStart = plane.PortalStartY.GetValueOrDefault();
            _portalEnd = plane.PortalEndY.GetValueOrDefault();
            _startIncr = plane.CeilDistIncr;
            _endIncr = plane.FloorDistIncr;
            _startSlopedIncr = plane.CeilDistIncrSloped;
            _endSlopedIncr = plane.FloorDistIncrSloped;
            _portalStartIncr = plane.PortalStartIncr.GetValueOrDefault();
            _portalEndIncr = plane.PortalEndIncr.GetValueOrDefault();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MoveTo(int column, bool sloped)
        {
            StartY = _start + _startIncr * column;
            EndY = _end + _endIncr * column;
            StartYSloped = _startSloped + _startSlopedIncr * column;
            EndYSloped = _endSloped + _endSlopedIncr * column;

            if (sloped)
            {
                PortalStartY = _portalStart + _portalStartIncr * column;
                PortalEndY = _portalEnd + _portalEndIncr * column;
            }
        }
    }
}
