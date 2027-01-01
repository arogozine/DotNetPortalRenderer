using RenderingEngine.Snapshot;
using Tooling;
using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Flats;
using RenderingEngine.Rendering.Skybox;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Threading;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

// AI Assisted
internal unsafe abstract class PortalRenderer : IFrameRenderer
{
    #region Resources and lifetime

    private readonly int _pixelWidth;
    private readonly int _pixelHeight;
    private readonly ColumnRange _strip;

    // backing fields of Map. The mirror table holds the real sectors followed by the mirrored copies.
    private readonly MapData _map = null!;
    private readonly MirroredSectorTable _mirrors = null!;

    // owned by the caller, so the images outlive this renderer
    private readonly TextureStore _textures;

    // native memory, freed by Dispose
    private readonly ColumnBuffers _columns;
    private readonly AlignedMemoryPool _screenPool;
    private readonly AlignedMemoryPool _rowDistancePool;
    private readonly AlignedMemoryPool _columnAnglePool;
    private readonly DynamicAlignedMemoryPool _spriteCachePool;

    // per-view state shared by the passes
    private readonly WallFrameBuffer _wallFrames = new();
    private readonly SpriteFrameBuffer _spriteFrames = new();

    // what the portals of a frame create, reused from one frame to the next. Only this thread takes from these.
    private readonly DynamicObjectPool<NeighborsToRender> _neighbors = new(static n => n.Reset());
    private readonly QuickArrayPool<MapWall> _parentWalls = new();

    // walls and flats
    private readonly ColumnClaimPass _columnClaims;
    private readonly FlatPass _flats;
    private readonly SkyboxPass _skybox;
    private readonly WallColumnMath _wallMath;
    private readonly WallDrawPass _wallDraw;

    // sprites and transparent walls
    private readonly SpriteCollector _spriteCollector;
    private readonly SpritePass _spritePass;

    // thread A is the calling thread, thread B is the worker
    private readonly RenderThreadState _threadStateA;
    private readonly RenderThreadState _threadStateB;
    private readonly RenderWorker _worker;

    // set by BeginFrame, before the worker is started. Both threads read it while the frame is drawn.
    private FrameContext _frame;

    private readonly SectorQueuePartitioner _partitioner = new();

    // per-frame collections, reused to avoid allocations
    private readonly List<NeighborsToRender> _sectorRenderQueue = [];
    private readonly SectorSet _renderedSectors = [];
    private readonly List<TransparentWall> _transparentWalls = [];  // front to back

    private bool _disposed;

    public required MapData Map
    {
        get => _map;
        init
        {
            _map = value;
            _wallFrames.PrepareMapWalls(value.Sectors);  // the render threads must not be the first to touch a wall
            _mirrors = new MirroredSectorTable(value.Sectors, _wallFrames);
        }
    }

    public void* Buffer { get; }

    /// <summary>how long the sprites and transparent walls of the last frame took, in <see cref="Stopwatch"/> ticks</summary>
    internal long SpriteStageTicks { get; private set; }

    /// <summary>the walls of the last frame, by portal layer</summary>
    internal LayerWalls LayerWalls { get; } = new();

    /// <summary>the renderer for a map of the given game</summary>
    public static PortalRenderer Create(GameResourceType gameResourceType, MapData map, TextureStore textures, int width, int height)
    {
        return gameResourceType == GameResourceType.Doom ?
            new DoomRenderer(width, height, textures) { Map = map } :
            new BuildRenderer(width, height, textures) { Map = map };
    }

    /// <param name="strip">the columns to draw, all of them by default. The rest of <see cref="Buffer"/> is left alone.</param>
    protected PortalRenderer(int width, int height, TextureStore textures, Func<FrameResources, GameRules> createRules,
        ColumnRange? strip = null)
    {
        _textures = textures;
        _pixelWidth = width;
        _pixelHeight = height;
        _strip = strip ?? new ColumnRange(0, width);
        ArgumentOutOfRangeException.ThrowIfNegative(_strip.From, nameof(strip));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(_strip.From, _strip.To, nameof(strip));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(_strip.To, width, nameof(strip));
        _columns = new ColumnBuffers(width);
        // a row more than is shown, so that there is room past the end of the last one
        _screenPool = AlignedMemoryPool.GeneratePool(width * (height + 1), 1);
        Buffer = _screenPool.GetBucketPtr(0);
        _columnAnglePool = AlignedMemoryPool.GeneratePool(width, 1);
        // the floor renderers load a vector of rows at a time, so there is room to read past the last one
        _rowDistancePool = AlignedMemoryPool.GeneratePool(height + Vector<float>.Count, 1);
        _spriteCachePool = DynamicAlignedMemoryPool.GeneratePool(width, (int)SpriteCachePoolBucket.WindowBottom + 1);

        FrameResources resources = new()
        {
            PixelWidth = width,
            PixelHeight = height,
            Strip = _strip,
            Buffer = Buffer,
            Columns = _columns,
            ColumnAngles = _columnAnglePool.GetBucketPtr<float>(0),
            RowDistances = _rowDistancePool.GetBucketPtr<float>(0),
            SpriteCacheMemoryPool = _spriteCachePool,
            WallFrames = _wallFrames,
            SpriteFrames = _spriteFrames,
            Textures = _textures
        };
        GameRules rules = createRules(resources);
        _columnClaims = new ColumnClaimPass(resources);
        _flats = new FlatPass(resources, rules);
        _skybox = new SkyboxPass(resources, rules);
        _wallMath = new WallColumnMath(resources);
        _wallDraw = new WallDrawPass(resources, _wallMath, _skybox);

        SpriteClipper spriteClipper = new(resources);
        _spriteCollector = new SpriteCollector(resources, spriteClipper);
        _spritePass = new SpritePass(resources, rules, spriteClipper);

        _threadStateA = new RenderThreadState(width, new WallSelector(resources));
        _threadStateB = new RenderThreadState(width, new WallSelector(resources));
        _worker = new RenderWorker(RenderQueuedSectorsOnWorker);

        GenerateAngleCache();
        GenerateCache();
    }

    /// <summary>
    /// Precache Angle for Skybox Rendering
    /// </summary>
    private void GenerateAngleCache()
    {
        float* columnAngles = _columnAnglePool.GetBucketPtr<float>(0);

        int width = this._pixelWidth;

        float cameraWidthIncr = 2.0f / width;
        float cameraRay = -EngineConstants.CameraPlaneX;

        for (int x = 0; x < width; x++, cameraRay += cameraWidthIncr)
        {
            columnAngles[x] = MathF.Atan(cameraRay);
        }
    }

    /// <summary>
    /// Precache Row Distances for Floor and Ceiling Rendering
    /// </summary>
    private void GenerateCache()
    {
        float* rowDistances = _rowDistancePool.GetBucketPtr<float>(0);

        int height = this._pixelHeight;
        int halfHeightInt = this._pixelHeight / 2;

        // rows are ranges with an exclusive end, so the bottom of the screen is looked up too
        for (int y = 0; y <= height; y++)
        {
            int lower = halfHeightInt - y;
            if (lower == 0)
            {
                lower = 1;
            }

            rowDistances[y] = height / (float)lower;
        }
    }

    /// <summary>
    /// stops the worker and frees the native memory. Must not be called while a frame is being drawn,
    /// and <see cref="Buffer"/> is not valid afterwards.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _worker.Dispose();
        _threadStateA.Dispose();
        _threadStateB.Dispose();
        _columns.Dispose();
        _screenPool.Dispose();
        _rowDistancePool.Dispose();
        _columnAnglePool.Dispose();
        _spriteCachePool.Dispose();
    }

    #endregion

    #region Frame

    public void* DrawFrame(FrameSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        DrawScreen(EyePlacement.KeepOffWalls(in snapshot.Eye, Map.Sectors), snapshot);

        return this.Buffer;
    }

    private void DrawScreen(in Eye eye, FrameSnapshot snapshot)
    {
        try
        {
            BeginFrame(in eye, snapshot);
            DrawSectors(in _frame);
        }
        catch
        {
            // the mirrored copies are kept between frames, and a failed frame can leave them half built
            _mirrors.Reset();
            throw;
        }
    }

    // drops what the last frame left behind, whether it was completed or not
    private void BeginFrame(in Eye eye, FrameSnapshot snapshot)
    {
        _sectorRenderQueue.Clear();
        _renderedSectors.Clear();
        _transparentWalls.Clear();
        LayerWalls.Clear();

        _neighbors.Reset();
        _parentWalls.ClearAndOptimize();
        _threadStateA.ResetFrame();
        _threadStateB.ResetFrame();

        _mirrors.BeginFrame();
        _spriteCollector.ResetFrame();
        _spritePass.BeginFrame();

        _columns.Reset(_pixelHeight, _strip);

        SectorTable sectors = new(_mirrors.Table, snapshot.Sectors, _mirrors.Mirrors);
        _frame = new FrameContext(in eye, _frame.Frame + 1, snapshot.AnimationSeconds, in sectors, snapshot.Sprites, snapshot.SpriteCount);
    }

    #endregion

    #region Traversal

    private void DrawSectors(in FrameContext frame)
    {
        NeighborsToRender initialNeighbor = _neighbors.GetOrCreate();
        initialNeighbor.Initialize(frame.Sectors[frame.Eye.Sector]);
        _sectorRenderQueue.Add(initialNeighbor);

        _ = _renderedSectors.Add(frame.Eye.Sector);

        int renderDepth = 0;

        do
        {
            // 1. Render the sectors of this depth, which returns the portals leading to the next one
            List<LeadingPortal> portalsForDepth = DrawScreenStep(in frame);

            // 2. Keep this depth's render window to clip its sprites with
            _spritePass.CacheWindowsForSpriteRendering(renderDepth);

            // 3. Queue the transparent walls. The queue is drawn in reverse, and each depth's go behind its sprites.
            foreach ((RenderablePortalWall renderableWall, _) in portalsForDepth)
            {
                Debug.Assert(renderableWall.Wall.Neighbor != null);

                if (renderableWall.IsPortalWithMiddleTexture)
                {
                    _transparentWalls.Add(new TransparentWall(renderableWall.Wall, renderDepth,
                        renderableWall.XLeft, renderableWall.XRight, renderableWall.Offset));
                }
            }

            // 4. Enqueue the sectors behind the portals for the next depth
            foreach (LeadingPortal portal in portalsForDepth)
            {
                EnqueueNeighbor(portal);
            }

            if (_wallMath.NewDepth() == RenderColumnStatus.FinishedRendering)
            {
                break;
            }
        }
        while (_sectorRenderQueue.Count > 0 && ++renderDepth < EngineConstants.MaxRenderDepth);

        long spriteStageStart = Stopwatch.GetTimestamp();
        RenderSpritesAndTransparentWalls(in frame);
        SpriteStageTicks = Stopwatch.GetTimestamp() - spriteStageStart;
    }

    // queues the sector behind a portal, with the walls that were looked through to get there
    private void EnqueueNeighbor(LeadingPortal portal)
    {
        (RenderablePortalWall renderableWall, NeighborsToRender from) = portal;

        Debug.Assert(renderableWall.Wall.Neighbor != null);
        Debug.Assert(renderableWall.XLeft <= renderableWall.XRight);

        // looking through a mirror leads into a copy of the sector
        MapSector? neighborSector = _mirrors.EnterNeighbor(renderableWall.Wall);

        if (neighborSector is null)
        {
            // nothing to enter, so close its columns or the sprites behind it would be drawn over it
            LayerWalls.CloseInLastLayer(renderableWall.XLeft);
            return;
        }

        // the next depth does not render these again
        ArraySegment<MapWall> parentWalls = _parentWalls.Request(from.ParentWalls.Count + 1);
        from.ParentWalls.CopyTo(parentWalls);
        parentWalls.AsSpan()[^1] = renderableWall.Wall;

        // sprites of real sectors are only drawn for the real view. Mirrored copies get their own sprites.
        if (_frame.Sectors.MirrorOf(neighborSector) is null)
        {
            _ = _renderedSectors.Add(neighborSector.Id);
        }

        NeighborsToRender neighborToRender = _neighbors.GetOrCreate();
        neighborToRender.Initialize(parentWalls, renderableWall, neighborSector);
        _sectorRenderQueue.Add(neighborToRender);
    }

    /// <summary>
    /// Draw all current sectors (one wall at a time) and return the portals that lead to the next depth.
    /// Splits <see cref="_sectorRenderQueue"/> across thread A (this thread, inline) and thread B (the
    /// dedicated <see cref="RenderWorker"/>) via <see cref="PartitionSectorQueue"/>.
    /// </summary>
    private List<LeadingPortal> DrawScreenStep(in FrameContext frame)
    {
        _threadStateA.PortalsForDepth.Clear();
        _threadStateB.PortalsForDepth.Clear();
        _threadStateA.Walls.Clear();
        _threadStateB.Walls.Clear();

        PartitionSectorQueue();

        bool useWorker = _threadStateB.SectorQueue.Count > 0;

        if (useWorker)
        {
            _worker.Start();
        }

        try
        {
            ReadOnlySpan<NeighborsToRender> queueA = CollectionsMarshal.AsSpan(_threadStateA.SectorQueue);
            for (int s = 0; s < queueA.Length; s++)
            {
                ProcessSectorEntry(in frame, queueA[s], _threadStateA);
            }
        }
        finally
        {
            // the worker shares the buffers and pools, so it has to finish even when this thread fails
            if (useWorker)
            {
                _worker.Wait();
            }
        }

        if (useWorker)
        {
            _worker.ThrowIfFailed();
        }

        _threadStateA.PortalsForDepth.AddRange(_threadStateB.PortalsForDepth);
        LayerWalls.AddLayer(_threadStateA.Walls, _threadStateB.Walls);

        _sectorRenderQueue.Clear();

        return _threadStateA.PortalsForDepth;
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

        ReadOnlySpan<NeighborsToRender> queue = CollectionsMarshal.AsSpan(_sectorRenderQueue);

        if (count == 1)
        {
            _threadStateA.SectorQueue.Add(queue[0]);
            return;
        }

        Debug.Assert(_threadStateA.SectorQueue.Count == 0);
        Debug.Assert(_threadStateB.SectorQueue.Count == 0);

        _partitioner.Partition(queue, _threadStateA.SectorQueue, _threadStateB.SectorQueue);
    }

    // runs on the worker thread. Sectors in the second queue are rendered with their own thread state.
    private void RenderQueuedSectorsOnWorker()
    {
        ReadOnlySpan<NeighborsToRender> queueB = CollectionsMarshal.AsSpan(_threadStateB.SectorQueue);

        for (int s = 0; s < queueB.Length; s++)
        {
            ProcessSectorEntry(in _frame, queueB[s], _threadStateB);
        }
    }

    #endregion

    #region Sector

    /// <summary>
    /// Process one queued sector: cull/sort its walls, compute its render window, and draw its
    /// floor/ceiling/walls, appending any resulting portal walls to <paramref name="state"/>'s output list.
    /// Called from both thread A (inline) and thread B (<see cref="RenderQueuedSectorsOnWorker"/>) against their
    /// own <see cref="RenderThreadState"/>, never against each other's.
    /// It needs no lock because <see cref="SectorQueuePartitioner"/> keeps a sector object on one thread per depth,
    /// and a sector only writes the cached state of its own walls.
    /// </summary>
    private void ProcessSectorEntry(in FrameContext frame, NeighborsToRender sectorInfo, RenderThreadState state)
    {
        MapSector sector = sectorInfo.Sector;
        WallSelector wallSelector = state.WallSelector;

        wallSelector.CalculateNeighborSlopeReferences(in frame, sector);

        // 1. Filter out walls outside the player's view and sort them closest to furthest
        ReadOnlySpan<MapWall> walls = wallSelector.DetermineWallsToRender(in frame, sector, sectorInfo.ParentWalls, sectorInfo);

        // 2. Determine where ceiling, floor, and walls start and end
        (RenderColumnStatus sectorStatus, int sectorFromX, int sectorToX) =
            _columnClaims.CalculateSectorWindow(in frame, sectorInfo, sector, state.RenderableWalls, state.PortalWalls, walls);

        // 3. Nothing to render, bail early
        if (sectorStatus == default || state.RenderableWalls.Count == 0)
        {
            return;
        }

        // 4. Render Floors, Ceilings, and Walls
        RenderSector(in frame, sectorInfo, sectorFromX, sectorToX, sectorStatus, state);
    }

    // the portals that lead on are kept by the thread for the next depth
    private void RenderSector(
        in FrameContext frame,
        NeighborsToRender sectorInfo,
        int sectorFromX, int sectorToX,
        RenderColumnStatus sectorStatus,
        RenderThreadState state)
    {
        MapSector sector = sectorInfo.Sector;
        ref readonly SectorState sectorState = ref frame.Sectors.StateOf(sector);
        List<RenderablePortalWall> renderableWalls = state.RenderableWalls;
        ColumnScratch scratch = state.Scratch;

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderFloor))
        {
            if (sectorState.FloorTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxFloorVector(in frame, sector, sectorFromX, sectorToX, scratch);
            }
            else
            {
                _flats.RenderFloorVector(in frame, sector, sectorFromX, sectorToX, scratch);
            }
        }

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderCeiling))
        {
            if (sectorState.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxVector(in frame, sector, sectorFromX, sectorToX, scratch);
            }
            else
            {
                _flats.RenderCeilingVector(in frame, sector, sectorFromX, sectorToX, scratch);
            }
        }

        bool canRenderWalls = sectorStatus.HasFlag(RenderColumnStatus.CanRenderWall);

        for (int s = 0; s < renderableWalls.Count; s++)
        {
            RenderablePortalWall renderableWall = renderableWalls[s];
            bool leadsOn = canRenderWalls && renderableWall.RenderColumnStatus.HasFlag(RenderColumnStatus.CanRenderWall) &&
                _wallDraw.DrawWall(in frame, renderableWall, scratch);

            if (leadsOn)
            {
                state.PortalsForDepth.Add(new LeadingPortal(renderableWall, sectorInfo));
            }

            RecordWall(in frame, state.Walls, renderableWall, leadsOn);
        }

        _wallMath.CalculateNewFloorCeiling(sectorFromX, sectorToX);
    }

    // a wall that does not lead on hides what is behind it
    private void RecordWall(in FrameContext frame, List<LayerWall> layerWalls, RenderablePortalWall renderableWall, bool leadsOn)
    {
        MapWall wall = renderableWall.Wall;
        ref readonly WallFrame wallFrame = ref _wallFrames.For(wall);

        layerWalls.Add(LayerWall.FromLine(renderableWall.XLeft, renderableWall.XRight, wallFrame.R1, wallFrame.R2, !leadsOn,
            frame.Sectors.ViewIdOf(wall.Sector)));
    }

    #endregion

    #region Sprites and transparent walls

    private void RenderSpritesAndTransparentWalls(in FrameContext frame)
    {
        CollectSprites(in frame);
        DrawBackToFront(in frame);
    }

    // the sprites of the real view, then those of each mirrored view, which are copies
    private void CollectSprites(in FrameContext frame)
    {
        _spriteCollector.BeginFrame(LayerWalls, frame.Eye.Yaw);
        _ = _spriteCollector.AddView(in frame, _renderedSectors, null);

        for (int v = 0; v < _mirrors.FrameViews.Count; v++)
        {
            _ = _spriteCollector.AddView(in frame, _mirrors.FrameSectorIds[v], _mirrors.FrameViews[v]);
        }
    }

    // far to near: the transparent walls of each depth, then its sprites
    private void DrawBackToFront(in FrameContext frame)
    {
        ReadOnlySpan<TransparentWall> walls = CollectionsMarshal.AsSpan(_transparentWalls);
        int w = walls.Length - 1;
        ColumnScratch scratch = _threadStateA.Scratch;  // drawn on the calling thread

        for (int depth = LayerWalls.LayerCount - 1; depth >= 0; depth--)
        {
            while (w >= 0 && walls[w].Depth == depth)
            {
                _spritePass.DrawTransparentWall(in frame, walls[w--], scratch);
            }

            foreach (SpriteInstance sprite in _spriteCollector.Layer(depth))
            {
                _spritePass.DrawSprite(in frame, sprite, depth, scratch);
            }
        }
    }

    #endregion
}
