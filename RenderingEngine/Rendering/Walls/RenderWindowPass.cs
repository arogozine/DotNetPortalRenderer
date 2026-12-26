using RenderingEngine.Rendering.Memory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using Tooling;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// decides which columns of a sector's window each wall claims. Safe to call from both render threads.
/// </summary>
internal sealed class RenderWindowPass : RenderPass
{
    public RenderWindowPass(FrameResources resources) : base(resources)
    {
    }

    public (RenderColumnStatus Status, int SectorFromX, int SectorToX) CalculateSectorWindow(
        NeighborsToRender sectorInfo,
        ReadOnlySpan<RenderableSector> sectors,
        RenderableSector sector,
        List<RenderablePortalWall> renderableWalls,
        DynamicObjectPool<RenderablePortalWall> portalWalls,
        Span<RenderableWall> walls)
    {
        renderableWalls.Clear();

        if (sector.Floor == sector.Ceiling)
        {
            return default;
        }

        RenderColumnStatus sectorStatus = default;

        int sectorFromX, sectorToX;

        if (sectorInfo.RenderableWall is { } renderableWall)
        {
            sectorFromX = renderableWall.XLeft;
            sectorToX = Math.Min(renderableWall.XRight, PixelWidth - 1);

            if (sectorFromX > sectorToX)
            {
                return default;
            }
        }
        else
        {
            // first sector
            (sectorFromX, sectorToX) = (0, PixelWidth - 1);
        }

        for (int s = 0; s < walls.Length; s++)
        {
            RenderableWall wall = walls[s];

            RenderColumnStatus status = ClaimWallColumns(wall, sector, sectors, sectorFromX, sectorToX, renderableWalls, portalWalls);
            sectorStatus |= status;
        }

        return (sectorStatus & RenderColumnStatus.NewRender, sectorFromX, sectorToX);
    }

    private RenderColumnStatus ClaimWallColumns(
        RenderableWall wall,
        RenderableSector sector,
        ReadOnlySpan<RenderableSector> sectors,
        int sectorFromX, int sectorToX,
        List<RenderablePortalWall> renderableWalls,
        DynamicObjectPool<RenderablePortalWall> portalWalls)
    {
        ref readonly WallFrame wallFrame = ref WallFrames.For(wall);
        int wallXLeft = wallFrame.XLeft;
        Debug.Assert(wall is not null);

        Span<RenderColumnStatus> renderStatus = MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

        (bool canRender, int wallFromX, int wallToX) = FindUnclaimedColumns(renderStatus, sectorFromX, sectorToX, wall);
        
        if (!canRender)
        {
            // don't render this wall, as it's not within the window or is fully obscured by other walls
            return default;
        }
        
        Span<int> wallStartClamped = MemoryPool.GetBucket<int>(MemoryPoolBucket.WallStartClamped);
        Span<int> wallEndClamped = MemoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);

        Span<int> portalFrom = MemoryPool.GetBucket<int>(MemoryPoolBucket.PortalFrom);
        Span<int> portalTo = MemoryPool.GetBucket<int>(MemoryPoolBucket.PortalTo);
        Span<int> portalFromClamped = MemoryPool.GetBucket<int>(MemoryPoolBucket.PortalFromClamped);
        Span<int> portalToClamped = MemoryPool.GetBucket<int>(MemoryPoolBucket.PortalToClamped);


        Span<int> ceilingStart = MemoryPool.GetBucket<int>(MemoryPoolBucket.CeilingStart);
        Span<int> floorEnd = MemoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);
        
        int offset = wallFromX > wallFrame.XLeft ? wallFromX - wallFrame.XLeft : 0;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo2(sectors, wall, in wallFrame, offset);
        WallEdges edges = new(in yPlaneInfo);

        Debug.Assert(wall.IsPortal ? wall.Neighbor != null : wall.Neighbor == null);

        RenderableSector? neighborSector = wall.IsPortal ? sectors[wall.Neighbor!.Value] : null;
        bool sloped = neighborSector is not null && (sector.Settings.Sloped || neighborSector.Settings.Sloped);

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
            ? WallPass.CalculatePortalOffsets(sectors, wall)
            : default;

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

                edges.Advance(sloped);

                continue;
            }

            if (runStart < 0)
            {
                runStart = x;
            }

            if (sloped || wall.IsPortal)
            {
                float pixelsPerHeight = (edges.EndY - edges.StartY) / sectorHeight;

                float ceilPixelOffset = pixelsPerHeight * ceilOffset;
                float floorPixelOffset = pixelsPerHeight * floorOffset;
                float portalToY = edges.EndY - floorPixelOffset;
                float portalFromY = edges.StartY - ceilPixelOffset;

                portalFrom[x] = portalFromClamped[x] = float.ConvertToIntegerNative<int>(portalFromY);
                portalTo[x] = portalToClamped[x] = float.ConvertToIntegerNative<int>(portalToY);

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

            status |= WallPass.RecalculateRenderWindow(x, true, renderStatus, ceilingStart, floorEnd, wallStartClamped, wallEndClamped);

            edges.Advance(sloped);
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
        ReadOnlySpan<RenderColumnStatus> status,
        int sectorFromX, int sectorToX,
        RenderableWall wall)
    {
        ref readonly WallFrame wallFrame = ref WallFrames.For(wall);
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
    // the edges of one wall at the current column, stepped one column at a time
    private struct WallEdges
    {
        public float StartY;
        public float EndY;
        public float StartYSloped;
        public float EndYSloped;

        // only set for sloped portals
        public float PortalStartY;
        public float PortalEndY;

        private readonly float _startIncr;
        private readonly float _endIncr;
        private readonly float _startSlopedIncr;
        private readonly float _endSlopedIncr;
        private readonly float _portalStartIncr;
        private readonly float _portalEndIncr;

        public WallEdges(in RenderablePlaneInfo plane)
        {
            StartY = plane.WallStartY;
            EndY = plane.WallEndY;
            StartYSloped = plane.WallStartYSloped;
            EndYSloped = plane.WallEndYSloped;
            PortalStartY = plane.PortalStartY.GetValueOrDefault();
            PortalEndY = plane.PortalEndY.GetValueOrDefault();
            _startIncr = plane.CeilDistIncr;
            _endIncr = plane.FloorDistIncr;
            _startSlopedIncr = plane.CeilDistIncrSloped;
            _endSlopedIncr = plane.FloorDistIncrSloped;
            _portalStartIncr = plane.PortalStartIncr.GetValueOrDefault();
            _portalEndIncr = plane.PortalEndIncr.GetValueOrDefault();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Advance(bool sloped)
        {
            StartY += _startIncr;
            EndY += _endIncr;
            StartYSloped += _startSlopedIncr;
            EndYSloped += _endSlopedIncr;

            if (sloped)
            {
                PortalStartY += _portalStartIncr;
                PortalEndY += _portalEndIncr;
            }
        }
    }
}
