using RenderingEngine.Memory;
using RenderingEngine.MapLoader;
using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Runtime.ExceptionServices;

namespace RenderingEngine.Engine.Renderer;

internal unsafe partial class PortalRenderer : IFrameRenderer
{
    protected readonly int PixelWidth;
    protected readonly int PixelHeight;
    public required RenderableSprite[] Sprites { get; init; }
    public required RenderableSector[] Sectors
    {
        get => _sectors;
        init
        {
            _sectors = value;
            _mirrors = new MirroredSectorTable(value, Context.WallFrames); // AI Assisted
        }
    }

    public void* Buffer { get; }

    private readonly (WallHelper A, WallHelper B) _wallHelper;
    private readonly SpriteHelper _spriteHelper;

    // AI Assisted: single frame counter shared by both WallHelper instances so per-wall memoization
    // (RenderableWall.CacheFrame) stays meaningful regardless of which thread touched a wall last.
    private int _frame = -1;

    private readonly RenderThreadState _threadStateA;
    private readonly RenderThreadState _threadStateB;

    // Doesn't change per frame
    private PlayerFrame? _playerStateSnapshot;

    protected readonly AlignedMemoryPool MemoryPool;

    protected readonly AssetStore Assets;

    // AI Assisted
    protected readonly RenderContext Context = new();

    // AI Assisted
    protected readonly TextureStore Textures = new();

    protected PortalRenderer(int width, int height, AssetStore assets)
    {
        PixelWidth = width;
        PixelHeight = height;
        Assets = assets;
        _spriteHelper = new SpriteHelper(width, height, assets, Context);
        _wallHelper = (new WallHelper(width, height, Context), new WallHelper(width, height, Context));

        _threadStateA = new RenderThreadState { UsePrimaryTempBuckets = true };
        _threadStateB = new RenderThreadState { UsePrimaryTempBuckets = false };

        MemoryPool = AlignedMemoryPool.GeneratePool(width, (int)MemoryPoolBucket.Buffer + height + 1);
        Buffer = MemoryPool.GetBucketPtr(MemoryPoolBucket.Buffer);

        SpriteCacheMemoryPool = DynamicAlignedMemoryPool.GeneratePool(width, (int)SpriteCachePoolBucket.RenderStatus + 1);

        GenerateAngleCache();
        GenerateCache();
    }

    /// <summary>
    /// Precache Angle for Skybox Rendering
    /// </summary>
    private void GenerateAngleCache()
    {
        float* angleCache = MemoryPool.GetBucketPtr<float>(MemoryPoolBucket.AngleCache);

        int width = this.PixelWidth;

        float cameraWidthIncr = 2.0f / width;
        float cameraRay = -EngineConstants.CameraPlaneX;

        for (int x = 0; x < width; x++, cameraRay += cameraWidthIncr)
        {
            angleCache[x] = MathF.Atan(cameraRay);
        }
    }

    private void GenerateCache()
    {
        float* cameraHeightToMapYPos = MemoryPool.GetBucketPtr<float>(MemoryPoolBucket.CameraHeightToMapYPos);

        int height = this.PixelHeight;
        int halfHeightInt = this.PixelHeight / 2;

        for (int y = 0; y < height; y++)
        {
            int lower = halfHeightInt - y;
            if (lower == 0)
            {
                lower = 1;
            }

            cameraHeightToMapYPos[y] = height / (float)lower;
        }
    }

    // avoid re-allocating lists to reduce memory pressure

    private readonly List<RenderWindowSnapshot> _transparentWalls = [];
    private readonly List<NeighborsToRender> _sectorRenderQueue = [];
    private readonly HashSet<int> _renderedSectors = [];

    // AI Assisted: backing fields of Sectors. The table holds the real sectors followed by the mirrored copies.
    private readonly RenderableSector[] _sectors = [];
    private readonly MirroredSectorTable _mirrors = null!;
    private readonly List<global::Tooling.ArraySegment<RenderableSprite>> _mirroredSprites = []; // AI Assisted

    // AI Assisted: a frame that fails must not leave anything behind for the next one
    private void DrawScreen(PlayerFrame player)
    {
        bool completed = false;

        try
        {
            DrawSectors(player);
            completed = true;
        }
        finally
        {
            _transparentWalls.Clear();
            _sectorRenderQueue.Clear();
            _renderedSectors.Clear();
            Context.Clear();

            if (!completed)
            {
                _mirrors.Reset();
            }
        }
    }

    private void DrawSectors(PlayerFrame player)
    {
        FillDepthZero();

        InitializeSharedVectors(player);

        _frame++;
        _mirrors.BeginFrame();

        NewRender();

        NeighborsToRender initialNeighbor = Context.NeighborsToRender.GetOrCreate();
        initialNeighbor.Initialize(_mirrors.Table[player.Sector]);
        _sectorRenderQueue.Add(initialNeighbor);

        _ = _renderedSectors.Add(player.Sector);

        int renderDepth = 0;

        do
        {
            // 1. Render all sectors at current depth and calculate new z buffer and render window
            List<RenderablePortalWall> neighborsForDepth = DrawScreenStep(player);

            // 2. Cache Distance and Window for Sprite Rendering
            CacheDepthAndStartEndBoundsForSpriteRendering(renderDepth);

            // 3. We render sprites after all the walls were rendered
            var spriteSnapShot = Context.RenderWindowSpriteSnapshot.GetOrCreate(renderDepth);
            {
                spriteSnapShot.Depth = renderDepth;
                spriteSnapShot.XLeft = 0;
                spriteSnapShot.XRight = PixelWidth;
                spriteSnapShot.RenderDepth = renderDepth;
            }
            _transparentWalls.Add(spriteSnapShot);

            // 4. We render transparent walls after all the walls were rendered
            foreach (RenderablePortalWall renderableWall in neighborsForDepth)
            {
                Debug.Assert(renderableWall.Wall.Neighbor != null);

                if (renderableWall.IsPortalWithMiddleTexture)
                {
                    var snapShot = Context.RenderWindowWallSnapshot.GetOrCreate();
                    {
                        snapShot.Depth = renderDepth;
                        snapShot.Offset = renderableWall.Offset;
                        snapShot.XLeft = renderableWall.XLeft;
                        snapShot.XRight = renderableWall.XRight;
                        snapShot.Wall = renderableWall.Wall;
                    }

                    _transparentWalls.Add(snapShot);
                }
            }

            // 5. Enqueue all portal walls for next depth
            foreach (RenderablePortalWall renderableWall in neighborsForDepth)
            {
                RenderableWall neighborWall = renderableWall.Wall;

                Debug.Assert(neighborWall.Neighbor != null);

                // looking through a mirror leads into a copy of the sector
                RenderableSector? neighborSector = _mirrors.EnterNeighbor(neighborWall);

                if (neighborSector is null)
                {
                    continue;
                }

                var pool = Context.RotatedWallArrayPool.Request(renderableWall.ParentWalls.Count + 1);
                renderableWall.ParentWalls.CopyTo(pool);
                pool.AsSpan()[^1] = renderableWall.Wall;

                // sprites of real sectors are only drawn for the real view. Mirrored copies get their own sprites.
                if (neighborSector.Definition.Mirror is null)
                {
                    _ = _renderedSectors.Add(neighborSector.Id);
                }

                NeighborsToRender neighborToRender = Context.NeighborsToRender.GetOrCreate();
                neighborToRender.Initialize(pool, renderableWall, neighborSector);

                Debug.Assert(renderableWall.XLeft <= renderableWall.XRight);

                _sectorRenderQueue.Add(neighborToRender);
            }

            if (NewDepth() == RenderColumnStatus.FinishedRendering)
            {
                break;
            }
        }
        while (_sectorRenderQueue.Count > 0 && ++renderDepth < EngineConstants.MaxRenderDepth);

        RenderSpritesAndTransparentWalls(player);
    }

    private void NewRender()
    {
        Span<RenderColumnStatus> status = MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        Span<int> floorEnd = MemoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);
        Span<int> wallEndSloped = MemoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);
        Span<float> distance = MemoryPool.GetBucket<float>(MemoryPoolBucket.Distance);

        status.Fill(RenderColumnStatus.NewRender);
        floorEnd.Fill(PixelHeight - 1);
        wallEndSloped.Fill(PixelHeight - 1);
        distance.Fill(float.MaxValue);

        MemoryPool.ClearBuckets(
            MemoryPoolBucket.PortalFrom, MemoryPoolBucket.PortalFromClamped,
            MemoryPoolBucket.PortalTo, MemoryPoolBucket.PortalToClamped,
            MemoryPoolBucket.CeilingStart,
            MemoryPoolBucket.TextureYIncrement, MemoryPoolBucket.StartingYTexturePosition);
    }

    /// <summary>
    /// Process one queued sector: cull/sort its walls, compute its render window, and draw its
    /// floor/ceiling/walls, appending any resulting portal walls to <paramref name="state"/>'s output list.
    /// Called from both thread A (inline) and thread B (<see cref="ConcurrentWorkerLoop"/>) against their
    /// own <see cref="RenderThreadState"/>, never against each other's.
    /// AI Assisted: needs no lock because <see cref="SectorQueuePartitioner"/> keeps a sector object on one thread per depth,
    /// and a sector only writes the cached state of its own walls.
    /// </summary>
    private void ProcessSectorEntry(
        NeighborsToRender sectorInfo, PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors, RenderThreadState state)
    {
        RenderableSector sector = sectorInfo.Sector;
        ReadOnlySpan<RenderableWall> parentWalls = sectorInfo.ParentWalls;
        Span<RenderableWall> walls;

        WallHelper wallHelper = state.UsePrimaryTempBuckets ? _wallHelper.A : _wallHelper.B;

        _wallHelper.A.CalculateNeighborSlopeReferences(player, sectors, sector); // AI Assisted

        // 1. Filter out walls outside the player's view and sort them closest to furthest
        walls = wallHelper.DetermineWallsToRender(sector, parentWalls, sectorInfo, player, _frame); // AI Assisted

        // 2. Determine where ceiling, floor, and walls start and end
        (RenderColumnStatus sectorStatus, int sectorFromX, int sectorToX) =
            CalculateRenderWindow(sectorInfo, sectors, sector, state.RenderableWalls, walls);

        // 3. Nothing to render, bail early
        if (sectorStatus == default || state.RenderableWalls.Count == 0)
        {
            return;
        }

        // 4. Render Floors, Ceilings, and Walls
        Span<RenderablePortalWall> neighbors = RenderSector(
            player, sector, sectorFromX, sectorToX, state.RenderableWalls, sectorStatus,
            state.UsePrimaryTempBuckets);

        // 5. Keep track of parent walls to avoid rendering them again
        for (int i = 0; i < neighbors.Length; i++)
        {
            neighbors[i].ParentWalls = sectorInfo.ParentWalls;
        }

        state.NeighborsForDepth.AddRange(neighbors);
    }

    /// <summary>
    /// Draw all current sectors (one wall at a time) and return the next set of portal walls to drawn.
    /// Splits <see cref="_sectorRenderQueue"/> across thread A (this thread, inline) and thread B (the
    /// dedicated <see cref="ConcurrentWorkerLoop"/> worker) via <see cref="PartitionSectorQueue"/>.
    /// </summary>
    /// <param name="player">Player information</param>
    /// <returns>Set of portal walls to render next</returns>
    private List<RenderablePortalWall> DrawScreenStep(PlayerFrame player)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        _threadStateA.NeighborsForDepth.Clear();
        _threadStateB.NeighborsForDepth.Clear();

        PartitionSectorQueue();

        bool useWorker = _threadStateB.SectorQueue.Count > 0;

        if (useWorker)
        {
            StartWorker();
        }

        try
        {
            Span<NeighborsToRender> queueA = CollectionsMarshal.AsSpan(_threadStateA.SectorQueue);
            for (int s = 0; s < queueA.Length; s++)
            {
                ProcessSectorEntry(queueA[s], player, sectors, _threadStateA);
            }
        }
        finally
        {
            // AI Assisted: the worker shares the buffers and pools, so it has to finish even when this thread fails
            if (useWorker)
            {
                _parallelRenderingDoneSemaphore.Wait();
            }
        }

        if (useWorker)
        {
            _workerFailure?.Throw();
        }

        _threadStateA.NeighborsForDepth.AddRange(_threadStateB.NeighborsForDepth);

        _sectorRenderQueue.Clear();

        return _threadStateA.NeighborsForDepth;
    }

    private void PartitionSectorQueue()
    {
        _threadStateA.SectorQueue.Clear();
        _threadStateB.SectorQueue.Clear();

        int count = _sectorRenderQueue.Count;

        if (count == 0)
        {
            return;
        }

        Span<NeighborsToRender> queue = CollectionsMarshal.AsSpan(_sectorRenderQueue);

        if (count == 1)
        {
            _threadStateA.SectorQueue.Add(queue[0]);
            return;
        }

        Debug.Assert(_threadStateA.SectorQueue.Count == 0);
        Debug.Assert(_threadStateB.SectorQueue.Count == 0);

        SectorQueuePartitioner.Partition(queue, _threadStateA.SectorQueue, _threadStateB.SectorQueue);
    }

    private void RenderSpritesAndTransparentWalls(PlayerFrame player)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        Span<float> depthBuffer = SpriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance);
        Span<RenderableSprite> playerVisibleSprites = _spriteHelper.GetSpritesForPlayer(player, Sprites, Sectors);

        // AI Assisted: sprites of the sectors that were copied for mirrored views are copied and mirrored the same way
        int viewCount = _mirrors.FrameViews.Count;
        List<global::Tooling.ArraySegment<RenderableSprite>> mirroredSprites = _mirroredSprites;
        mirroredSprites.Clear();

        for (int v = 0; v < viewCount; v++)
        {
            mirroredSprites.Add(_spriteHelper.GetMirroredSprites(player, Sprites, Sectors, _mirrors.FrameViews[v], _mirrors.FrameSectorIds[v]));
        }

        // render transparent walls and sprites
        Span<RenderWindowSnapshot> transparentWallsSpan = CollectionsMarshal.AsSpan(_transparentWalls);
        for (int i = transparentWallsSpan.Length - 1; i >= 0; i--)
        {
            RenderWindowSnapshot renderableWall = transparentWallsSpan[i];

            if (renderableWall is RenderWindowWallSnapshot transparentWall)
            {
                DrawTransparentWall(sectors, transparentWall);
            }
            else if (renderableWall is RenderWindowSpriteSnapshot sectorSprites)
            {
                int renderDepth = sectorSprites.RenderDepth;
                Span<float> currentDistance = depthBuffer[(PixelWidth * renderDepth)..];
                Span<float> nextDistance =
                    (--renderDepth) >= 0 ? depthBuffer[(PixelWidth * renderDepth)..] : default;

                List<RenderableSprite> sprites = _spriteHelper.FilterOutSpritesOutsideDepth(playerVisibleSprites,
                    _renderedSectors, currentDistance, nextDistance);

                foreach (RenderableSprite s in sprites)
                {
                    DrawSprite(player, sectors, s, sectorSprites);
                }

                for (int v = 0; v < viewCount; v++)
                {
                    sprites = _spriteHelper.FilterOutSpritesOutsideDepth(mirroredSprites[v], _mirrors.FrameSectorIds[v],
                        currentDistance, nextDistance);

                    foreach (RenderableSprite s in sprites)
                    {
                        DrawSprite(player, sectors, s, sectorSprites);
                    }
                }
            }
        }
    }
    
    private (RenderColumnStatus Status, int SectorFromX, int SectorToX) CalculateRenderWindow(
        NeighborsToRender sectorInfo,
        ReadOnlySpan<RenderableSector> sectors,
        RenderableSector sector,
        List<RenderablePortalWall> renderableWalls,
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

            RenderColumnStatus status = CalculateRenderWindow(wall, sector, sectors, sectorFromX, sectorToX, renderableWalls);
            sectorStatus |= status;
        }

        return (sectorStatus & RenderColumnStatus.NewRender, sectorFromX, sectorToX);

    }

    private readonly SemaphoreSlim _concurrentWorkAvailableSemaphore = new(0, 1);
    private readonly SemaphoreSlim _parallelRenderingDoneSemaphore = new(0, 1);
    private Thread? _worker;
    private ExceptionDispatchInfo? _workerFailure;
    private volatile bool _stopWorker;
    private bool _disposed;

    private Span<RenderablePortalWall> RenderSector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        List<RenderablePortalWall> renderableWalls,
        RenderColumnStatus sectorStatus,
        bool usePrimaryTempBuckets)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderFloor))
        {
            if (sector.FloorTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                RenderSkyboxFloorVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
            else
            {
                RenderFloorVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
        }

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderCeiling))
        {
            if (sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                RenderSkyboxVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
            else
            {
                RenderCeilingVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
        }

        Span<RenderablePortalWall> pool;

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderWall))
        {
            pool = Context.RenderablePortalWall.Request(renderableWalls.Count);

            int j = 0;
            for (int s = 0; s < renderableWalls.Count; s++)
            {
                RenderablePortalWall renderableWall = renderableWalls[s];

                if (!renderableWall.RenderColumnStatus.HasFlag(RenderColumnStatus.CanRenderWall))
                {
                    continue;
                }

                RenderableWall wall = renderableWall.Wall;

                bool wallDrawn = wall.IsPortal ?
                    DrawPortalWall(player, sectors, renderableWall, usePrimaryTempBuckets) :
                    DrawBasicWall(player, renderableWall, usePrimaryTempBuckets);

                if (wallDrawn && wall.IsPortal)
                {
                    pool[j++] = renderableWall;
                }
            }

            pool = pool[..j];
        }
        else
        {
            pool = [];
        }

        CalculateNewFloorCeiling(sectorFromX, sectorToX);

        return pool;
    }
    
    // AI Assisted: the worker is created on first use
    private void StartWorker()
    {
        if (_worker is null)
        {
            _worker = new Thread(ConcurrentWorkerLoop) { IsBackground = true, Name = "Render Worker" };
            _worker.Start();
        }

        _workerFailure = null;
        _ = _concurrentWorkAvailableSemaphore.Release();
    }

    // AI Assisted: failures are handed to the thread that draws the frame
    private void ConcurrentWorkerLoop()
    {
        while (true)
        {
            _concurrentWorkAvailableSemaphore.Wait();

            if (_stopWorker)
            {
                return;
            }

            try
            {
                ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
                Span<NeighborsToRender> queueB = CollectionsMarshal.AsSpan(_threadStateB.SectorQueue);

                for (int s = 0; s < queueB.Length; s++)
                {
                    ProcessSectorEntry(queueB[s], _playerStateSnapshot!, sectors, _threadStateB);
                }
            }
            catch (Exception ex)
            {
                _workerFailure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                _ = _parallelRenderingDoneSemaphore.Release();
            }
        }
    }

    private RenderColumnStatus CalculateRenderWindow(
        RenderableWall wall,
        RenderableSector sector,
        ReadOnlySpan<RenderableSector> sectors,
        int sectorFromX, int sectorToX,
        List<RenderablePortalWall> renderableWalls)
    {
        ref WallFrame wallFrame = ref Context.WallFrames.For(wall);
        int wallXLeft = wallFrame.XLeft;
        Debug.Assert(wall is not null);

        Span<RenderColumnStatus> renderStatus = MemoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

        (bool canRender, int wallFromX, int wallToX) = SetWallToCalculate(renderStatus, sectorFromX, sectorToX, wall);
        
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
        float wallStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float wallEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;
        float wallStartYClamped = yPlaneInfo.WallStartYSloped;
        float ceilDistIncrSloped = yPlaneInfo.CeilDistIncrSloped;
        float wallEndYClamped = yPlaneInfo.WallEndYSloped;
        float floorDistIncrSloped = yPlaneInfo.FloorDistIncrSloped;
        float? portalStartY = yPlaneInfo.PortalStartY;
        float? portalEndY = yPlaneInfo.PortalEndY;
        float? portalStartIncr = yPlaneInfo.PortalStartIncr;
        float? portalEndIncr = yPlaneInfo.PortalEndIncr;

        Debug.Assert(wall.IsPortal ? wall.Neighbor != null : wall.Neighbor == null);

        RenderableSector? neighborSector = wall.IsPortal ? sectors[wall.Neighbor!.Value] : null;
        bool sloped = neighborSector is not null && (sector.Settings.Sloped || neighborSector.Settings.Sloped);

        // minor performance hack
        bool upperWallIsSkybox = sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox) &&
            !wall.IsPortal && wall.MiddleTexture?.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox) == true; // AI Assisted

        if (wallToX < wallFromX)
        {
            return default;
        }

        RenderColumnStatus wallStatus = default;
        // AI Assisted: every run of unclaimed columns becomes its own fragment, however narrow,
        // so a claimed column is always drawn
        RenderColumnStatus status = default;
        int runStart = -1;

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

                wallStartY += ceilDistIncr;
                wallEndY += floorDistIncr;
                wallStartYClamped += ceilDistIncrSloped;
                wallEndYClamped += floorDistIncrSloped;

                if (sloped)
                {
                    portalStartY += portalStartIncr;
                    portalEndY += portalEndIncr;
                }

                continue;
            }

            if (runStart < 0)
            {
                runStart = x;
            }

            if (sloped || wall.IsPortal)
            {
                (float sectorHeight, float ceilOffset, float floorOffset) = CalculatePortalOffsets(sectors, wall);

                float pixelsPerHeight = (wallEndY - wallStartY) / sectorHeight;

                float ceilPixelOffset = pixelsPerHeight * ceilOffset;
                float floorPixelOffset = pixelsPerHeight * floorOffset;
                float portalToY = wallEndY - floorPixelOffset;
                float portalFromY = wallStartY - ceilPixelOffset;


                portalFrom[x] = portalFromClamped[x] = float.ConvertToIntegerNative<int>(portalFromY);
                portalTo[x] = portalToClamped[x] = float.ConvertToIntegerNative<int>(portalToY);

                if (sloped)
                {
                    portalFromClamped[x] = float.ConvertToIntegerNative<int>(portalStartY!.Value);
                    portalToClamped[x] = float.ConvertToIntegerNative<int>(portalEndY!.Value);
                }

            }

            int wallStartYClampedInt = float.ConvertToIntegerNative<int>(wallStartYClamped);
            int wallEndYClampedInt = float.ConvertToIntegerNative<int>(wallEndYClamped);

            wallStartClamped[x] = upperWallIsSkybox ? wallEndYClampedInt : wallStartYClampedInt;
            wallEndClamped[x] = wallEndYClampedInt;

            status |= RecalculateRenderWindow(x, true, renderStatus, ceilingStart, floorEnd, wallStartClamped, wallEndClamped);

            wallStartY += ceilDistIncr;
            wallEndY += floorDistIncr;
            wallStartYClamped += ceilDistIncrSloped;
            wallEndYClamped += floorDistIncrSloped;

            if (sloped)
            {
                portalStartY += portalStartIncr;
                portalEndY += portalEndIncr;
            }
        }

        if (runStart >= 0)
        {
            AddFragment(runStart, wallToX);
        }

        return wallStatus;

        void AddFragment(int fromX, int toX)
        {
            RenderablePortalWall rw = Context.RenderablePortalWallPool.GetOrCreate();
            rw.Initialize(wall, fromX, toX, fromX - wallXLeft, status);
            renderableWalls.Add(rw);

            wallStatus |= status;
            status = default;
        }
    }

    private (bool CanRender, int WallFromX, int WallToX) SetWallToCalculate(
        ReadOnlySpan<RenderColumnStatus> status,
        int sectorFromX, int sectorToX,
        RenderableWall wall)
    {
        ref WallFrame wallFrame = ref Context.WallFrames.For(wall);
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

    [MemberNotNull(nameof(_playerStateSnapshot))]
    public void* DrawFrame(PlayerFrame playerStateSnapshot)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _playerStateSnapshot = playerStateSnapshot;

        DrawScreen(playerStateSnapshot);

        return this.Buffer;
    }

    /// <summary>
    /// AI Assisted: stops the worker. Must not be called while a frame is being drawn.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_worker is not null)
        {
            _stopWorker = true;
            _ = _concurrentWorkAvailableSemaphore.Release();
            _worker.Join();
        }

        _concurrentWorkAvailableSemaphore.Dispose();
        _parallelRenderingDoneSemaphore.Dispose();
    }
}