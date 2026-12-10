using RenderingEngine.MapLoader;
using RenderingEngine.Tooling;
using SoftwareRendererModels;

namespace RenderingEngine.Engine
{
    internal unsafe partial class PortalRenderer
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
                _mirrors = new MirroredSectorTable(value, GameRenderStateLoader.ParseMapSector); // AI Assisted
            }
        }

        public void* Buffer { get; }

        private readonly (WallHelper A, WallHelper B) _wallHelper;
        private readonly SpriteHelper SpriteHelper;

        // AI Assisted: single frame counter shared by both WallHelper instances so per-wall memoization
        // (RenderableWall.LastComputedFrame) stays meaningful regardless of which thread touched a wall last.
        private int frame = -1;

        private readonly RenderThreadState threadStateA;
        private readonly RenderThreadState threadStateB;

        // Doesn't change per frame
        private PortalPlayerSnapshot? PlayerStateShapshot;

        protected readonly AlignedMemoryPool memoryPool;

        protected PortalRenderer(int width, int height, CancellationToken cancellationToken)
        {
            PixelWidth = width;
            PixelHeight = height;
            SpriteHelper = new SpriteHelper(width, height);
            _wallHelper = (new WallHelper(width, height), new WallHelper(width, height));

            threadStateA = new RenderThreadState { UsePrimaryTempBuckets = true };
            threadStateB = new RenderThreadState { UsePrimaryTempBuckets = false };

            memoryPool = AlignedMemoryPool.GeneratePool(width, (int)MemoryPoolBucket.Buffer + height + 1);
            Buffer = memoryPool.GetBucketPtr(MemoryPoolBucket.Buffer);

            spriteCacheMemoryPool = DynamicAlignedMemoryPool.GeneratePool(width, (int)SpriteCachePoolBucket.RenderStatus + 1);

            GenerateAngleCache();
            GenerateCache();

            _ = Task.Factory
                .StartNew(() => ConcurrentWorkerLoop(cancellationToken), cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .ContinueWith(static (Task t) =>
                {
                    AsyncLogger.Default.AddLog(LogSeverity.Error, "Concurrent Worker Thread Faulted", t.Exception);
                    Debug.WriteLine(t.Exception);
                    Debugger.Break();
                }, TaskContinuationOptions.OnlyOnFaulted);
        }

        /// <summary>
        /// Precache Angle for Skybox Rendering
        /// </summary>
        private void GenerateAngleCache()
        {
            float* angleCache = memoryPool.GetBucketPtr<float>(MemoryPoolBucket.AngleCache);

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
            float* cameraHeightToMapYPos = memoryPool.GetBucketPtr<float>(MemoryPoolBucket.CameraHeightToMapYPos);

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

        private readonly List<RenderableSpriteSnapshot> transparentWalls = [];
        private readonly List<NeighborsToRender> sectorRenderQueue = [];
        private readonly HashSet<int> renderedSectors = [];

        // AI Assisted: backing fields of Sectors. The table holds the real sectors followed by the mirrored copies.
        private readonly RenderableSector[] _sectors = [];
        private readonly MirroredSectorTable _mirrors = null!;
        private readonly List<global::Tooling.ArraySegment<RenderableSprite>> _mirroredSprites = []; // AI Assisted

        private void DrawScreen(PortalPlayerSnapshot player)
        {
            FillDepthZero();

            InitializeSharedVectors(player);

            frame++;
            _mirrors.BeginFrame();

            NewRender();

            NeighborsToRender initialNeighbor = ObjectPool.NeighborsToRender.GetOrCreate();
            initialNeighbor.Initialize(_mirrors.Table[player.Sector]);
            sectorRenderQueue.Add(initialNeighbor);

            _ = renderedSectors.Add(player.Sector);

            int renderDepth = 0;

            do
            {
                // 1. Render all sectors at current depth and calculate new z buffer and render window
                List<RenderablePortalWall> neighborsForDepth = DrawScreenStep(player);

                // 2. Cache Distance and Window for Sprite Rendering
                CacheDepthAndStartEndBoundsForSpriteRendering(renderDepth);

                // 3. We render sprites after all the walls were rendered
                var spriteSnapShot = ObjectPool.RenderWindowSpriteSnapshot.GetOrCreate(renderDepth);
                {
                    spriteSnapShot.Depth = renderDepth;
                    spriteSnapShot.XLeft = 0;
                    spriteSnapShot.XRight = PixelWidth;
                    spriteSnapShot.RenderDepth = renderDepth;
                }
                transparentWalls.Add(spriteSnapShot);

                // 4. We render transparent walls after all the walls were rendered
                foreach (RenderablePortalWall renderableWall in neighborsForDepth)
                {
                    Debug.Assert(renderableWall.Wall.Neighbor != null);

                    if (renderableWall.IsPortalWithMiddleTexture)
                    {
                        var snapShot = ObjectPool.RenderWindowWallSnapshot.GetOrCreate();
                        {
                            snapShot.Depth = renderDepth;
                            snapShot.Offset = renderableWall.Offset;
                            snapShot.XLeft = renderableWall.XLeft;
                            snapShot.XRight = renderableWall.XRight;
                            snapShot.Wall = renderableWall.Wall;
                        }

                        transparentWalls.Add(snapShot);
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

                    NeighborsToRender neighborToRender = ObjectPool.NeighborsToRender.GetOrCreate();

                    var pool = ObjectPool.RotatedWallArrayPool.Request(renderableWall.ParentWalls.Count + 1);
                    renderableWall.ParentWalls.CopyTo(pool);
                    pool.AsSpan()[^1] = renderableWall.Wall;

                    // sprites of real sectors are only drawn for the real view. Mirrored copies get their own sprites.
                    if (neighborSector.MapSector.Mirror is null)
                    {
                        _ = renderedSectors.Add(neighborSector.Id);
                    }

                    neighborToRender.Initialize(pool, renderableWall, neighborSector);

                    Debug.Assert(renderableWall.XLeft <= renderableWall.XRight);

                    sectorRenderQueue.Add(neighborToRender);
                }

                if (NewDepth() == RenderColumnStatus.FinishedRendering)
                {
                    renderDepth++;
                    break;
                }
            }
            while (sectorRenderQueue.Count > 0 && ++renderDepth < EngineConstants.MaxRenderDepth);

            RenderSpritesAndTransparentWalls(player);

            transparentWalls.Clear();
            sectorRenderQueue.Clear();
            renderedSectors.Clear();

            ObjectPool.Clear();
        }

        private void NewRender()
        {
            Span<RenderColumnStatus> status = memoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
            Span<int> floorEnd = memoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);
            Span<int> wallEndSloped = memoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);
            Span<float> distance = memoryPool.GetBucket<float>(MemoryPoolBucket.Distance);

            status.Fill(RenderColumnStatus.NewRender);
            floorEnd.Fill(PixelHeight - 1);
            wallEndSloped.Fill(PixelHeight - 1);
            distance.Fill(float.MaxValue);

            memoryPool.ClearBuckets(
                MemoryPoolBucket.PortalFrom, MemoryPoolBucket.PortalFromClamped,
                MemoryPoolBucket.PortalTo, MemoryPoolBucket.PortalToClamped,
                MemoryPoolBucket.CeilingStart,
                MemoryPoolBucket.TextureYIncrement, MemoryPoolBucket.StartingYTexturePosition);
        }

        private readonly Lock _windowCalculationLock = new();

        /// <summary>
        /// Rotates every wall of every sector queued for this depth up front, single-threaded. Runs after <see cref="PartitionSectorQueue"/>
        /// but before thread B is released via <see cref="concurrentWorkAvailableSemaphore"/> and before thread A's
        /// own <see cref="ProcessSectorEntry"/> loop starts, so no lock is needed here. This means rotation is
        /// already cached (see <see cref="RenderableWall.HasCachedState"/>) by the time <see cref="ProcessSectorEntry"/>
        /// runs on either thread, shrinking the work done under <see cref="_windowCalculationLock"/> there.
        /// </summary>
        private void PreRotateQueuedWalls(PortalPlayerSnapshot player)
        {
            Span<NeighborsToRender> queue = CollectionsMarshal.AsSpan(sectorRenderQueue);

            for (int i = 0; i < queue.Length; i++)
            {
                NeighborsToRender entry = queue[i];
                RenderableSector sector = entry.Sector;

                WallHelper.PreRotateSectorWalls(sector, player, frame);
            }
        }

        /// <summary>
        /// Process one queued sector: cull/sort its walls, compute its render window, and draw its
        /// floor/ceiling/walls, appending any resulting portal walls to <paramref name="state"/>'s output list.
        /// Called from both thread A (inline) and thread B (<see cref="ConcurrentWorkerLoop"/>) against their
        /// own <see cref="RenderThreadState"/>, never against each other's.
        /// </summary>
        private void ProcessSectorEntry(
            NeighborsToRender sectorInfo, PortalPlayerSnapshot player,
            ReadOnlySpan<RenderableSector> sectors, RenderThreadState state)
        {
            RenderableSector sector = sectorInfo.Sector;
            ReadOnlySpan<RenderableWall> parentWalls = sectorInfo.ParentWalls;
            Span<RenderableWall> walls;

            WallHelper wallHelper = state.UsePrimaryTempBuckets ? _wallHelper.A : _wallHelper.B;

            WallHelper.CalculateNeighborSlopeReferences(player, sectors, sector); // AI Assisted

            // 1. Filter out walls outside the player's view and sort them closest to furthest
            lock (_windowCalculationLock)
            {
                walls = wallHelper.DetermineWallsToRender(sector, parentWalls, sectorInfo, player, frame);
            }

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
        /// Splits <see cref="sectorRenderQueue"/> across thread A (this thread, inline) and thread B (the
        /// dedicated <see cref="ConcurrentWorkerLoop"/> worker) via <see cref="PartitionSectorQueue"/>.
        /// </summary>
        /// <param name="player">Player information</param>
        /// <returns>Set of portal walls to render next</returns>
        private List<RenderablePortalWall> DrawScreenStep(PortalPlayerSnapshot player)
        {
            ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

            threadStateA.NeighborsForDepth.Clear();
            threadStateB.NeighborsForDepth.Clear();

            PartitionSectorQueue();

            PreRotateQueuedWalls(player);

            bool useWorker = threadStateB.SectorQueue.Count > 0;

            if (useWorker)
            {
                _ = concurrentWorkAvailableSemaphore.Release();
            }

            Span<NeighborsToRender> queueA = CollectionsMarshal.AsSpan(threadStateA.SectorQueue);
            for (int s = 0; s < queueA.Length; s++)
            {
                ProcessSectorEntry(queueA[s], player, sectors, threadStateA);
            }

            if (useWorker)
            {
                parallelRenderingDoneSemaphore.Wait();
            }

            threadStateA.NeighborsForDepth.AddRange(threadStateB.NeighborsForDepth);

            sectorRenderQueue.Clear();

            return threadStateA.NeighborsForDepth;
        }

        private void PartitionSectorQueue()
        {
            threadStateA.SectorQueue.Clear();
            threadStateB.SectorQueue.Clear();

            int count = sectorRenderQueue.Count;

            if (count == 0)
            {
                return;
            }

            Span<NeighborsToRender> queue = CollectionsMarshal.AsSpan(sectorRenderQueue);

            if (count == 1)
            {
                threadStateA.SectorQueue.Add(queue[0]);
                return;
            }

            Debug.Assert(threadStateA.SectorQueue.Count == 0);
            Debug.Assert(threadStateB.SectorQueue.Count == 0);

            SectorQueuePartitioner.Partition(queue, threadStateA.SectorQueue, threadStateB.SectorQueue);
        }

        private void RenderSpritesAndTransparentWalls(PortalPlayerSnapshot player)
        {
            ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

            Span<float> depthBuffer = spriteCacheMemoryPool.GetBucket<float>(SpriteCachePoolBucket.Distance);
            Span<RenderableSprite> playerVisibleSprites = SpriteHelper.GetSpritesForPlayer(player, Sprites, Sectors);

            // AI Assisted: sprites of the sectors that were copied for mirrored views are copied and mirrored the same way
            int viewCount = _mirrors.FrameViews.Count;
            List<global::Tooling.ArraySegment<RenderableSprite>> mirroredSprites = _mirroredSprites;
            mirroredSprites.Clear();

            for (int v = 0; v < viewCount; v++)
            {
                mirroredSprites.Add(SpriteHelper.GetMirroredSprites(player, Sprites, Sectors, _mirrors.FrameViews[v], _mirrors.FrameSectorIds[v]));
            }

            // render transparent walls and sprites
            Span<RenderableSpriteSnapshot> transparentWallsSpan = CollectionsMarshal.AsSpan(transparentWalls);
            for (int i = transparentWallsSpan.Length - 1; i >= 0; i--)
            {
                RenderableSpriteSnapshot renderableWall = transparentWallsSpan[i];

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

                    List<RenderableSprite> sprites = SpriteHelper.FilterOutSpritesOutsideDepth(playerVisibleSprites,
                        renderedSectors, currentDistance, nextDistance);

                    foreach (RenderableSprite s in sprites)
                    {
                        DrawSprite(player, sectors, s, sectorSprites);
                    }

                    for (int v = 0; v < viewCount; v++)
                    {
                        sprites = SpriteHelper.FilterOutSpritesOutsideDepth(mirroredSprites[v], _mirrors.FrameSectorIds[v],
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

            if (sector.Floor == sector.Ceil)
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

        private readonly SemaphoreSlim concurrentWorkAvailableSemaphore = new(0, 1);
        private readonly SemaphoreSlim parallelRenderingDoneSemaphore = new(0, 1);

        private Span<RenderablePortalWall> RenderSector(
            PortalPlayerSnapshot player,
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
                if (sector.CeilTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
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
                pool = ObjectPool.RenderablePortalWall.Request(renderableWalls.Count);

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
        
        private void ConcurrentWorkerLoop(CancellationToken cancellationToken)
        {
            try
            {
                while (true)
                {
                    concurrentWorkAvailableSemaphore.Wait(cancellationToken);

                    ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
                    Span<NeighborsToRender> queueB = CollectionsMarshal.AsSpan(threadStateB.SectorQueue);

                    for (int s = 0; s < queueB.Length; s++)
                    {
                        ProcessSectorEntry(queueB[s], PlayerStateShapshot!, sectors, threadStateB);
                    }
                    _ = parallelRenderingDoneSemaphore.Release();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AsyncLogger.Default.AddLog(LogSeverity.Error, "Secondary Rendering Thread Failure", ex);
                Environment.Exit(1);
            }
        }

        private RenderColumnStatus CalculateRenderWindow(
            RenderableWall wall,
            RenderableSector sector,
            ReadOnlySpan<RenderableSector> sectors,
            int sectorFromX, int sectorToX,
            List<RenderablePortalWall> renderableWalls)
        {
            Debug.Assert(wall is not null);

            Span<RenderColumnStatus> renderStatus = memoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

            (bool canRender, int wallFromX, int wallToX) = SetWallToCalculate(renderStatus, sectorFromX, sectorToX, wall);
            
            if (!canRender)
            {
                // don't render this wall, as it's not within the window or is fully obscured by other walls
                return default;
            }
            
            Span<int> wallStartClamped = memoryPool.GetBucket<int>(MemoryPoolBucket.WallStartClamped);
            Span<int> wallEndClamped = memoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);

            Span<int> portalFrom = memoryPool.GetBucket<int>(MemoryPoolBucket.PortalFrom);
            Span<int> portalTo = memoryPool.GetBucket<int>(MemoryPoolBucket.PortalTo);
            Span<int> portalFromClamped = memoryPool.GetBucket<int>(MemoryPoolBucket.PortalFromClamped);
            Span<int> portalToClamped = memoryPool.GetBucket<int>(MemoryPoolBucket.PortalToClamped);


            Span<int> ceilingStart = memoryPool.GetBucket<int>(MemoryPoolBucket.CeilingStart);
            Span<int> floorEnd = memoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);
            
            int offset = wallFromX > wall.XLeft ? wallFromX - wall.XLeft : 0;

            RenderablePlaneInfo yPlaneInfo = MathFormulas.CalculateLeftWallYPlaneInfo2(sectors, wall, offset);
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
            bool upperWallIsSkybox = sector.CeilTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox) &&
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
                RenderablePortalWall rw = ObjectPool.RenderablePortalWallPool.GetOrCreate();
                rw.Initialize(wall, fromX, toX, fromX - wall.XLeft, status);
                renderableWalls.Add(rw);

                wallStatus |= status;
                status = default;
            }
        }

        private static (bool CanRender, int WallFromX, int WallToX) SetWallToCalculate(
            ReadOnlySpan<RenderColumnStatus> status,
            int sectorFromX, int sectorToX,
            RenderableWall wall)
        {
            // clamp to sector window
            int wallFromX = Math.Max(sectorFromX, wall.XLeft);
            int wallToX = Math.Min(sectorToX, wall.XRight);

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

        [MemberNotNull(nameof(PlayerStateShapshot))]
        public void* DrawFrame(PortalPlayerSnapshot playerStateSnapshot)
        {
            PlayerStateShapshot = playerStateSnapshot;

            DrawScreen(playerStateSnapshot);

            return this.Buffer;
        }
    }
}