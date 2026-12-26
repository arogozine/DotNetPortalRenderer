using Tooling;
using System.Numerics;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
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
    private readonly int _pixelWidth;
    private readonly int _pixelHeight;

    // backing fields of Sectors. The mirror table holds the real sectors followed by the mirrored copies.
    private readonly RenderableSector[] _sectors = [];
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
    private readonly QuickArrayPool<RenderableWall> _parentWalls = new();

    // walls and flats
    private readonly RenderWindowPass _window;
    private readonly FlatPass _flats;
    private readonly SkyboxPass _skybox;
    private readonly WallPass _walls;
    private readonly WallDrawPass _wallDraw;

    // sprites and transparent walls
    private readonly SpriteHelper _spriteHelper;
    private readonly SpriteClipper _spriteClipper;
    private readonly SpritePass _spritePass;

    // thread A is the calling thread, thread B is the worker
    private readonly RenderThreadState _threadStateA;
    private readonly RenderThreadState _threadStateB;
    private readonly RenderWorker _worker;

    // the player as seen by the renderer
    private readonly PlayerFrame _eye = new();

    // set to _eye by DrawFrame, for the worker to read while the frame is drawn
    private PlayerFrame? _playerStateSnapshot;

    // counts frames. Both threads pass it to their WallHelper, so that what is cached for a wall
    // (WallFrame.CacheFrame) stays valid whichever thread touched the wall last.
    private int _frame = -1;

    private readonly SectorQueuePartitioner _partitioner = new();

    // per-frame collections, reused to avoid allocations
    private readonly List<NeighborsToRender> _sectorRenderQueue = [];
    private readonly HashSet<int> _renderedSectors = [];
    private readonly List<TransparentWall> _transparentWalls = [];  // front to back

    private bool _disposed;

    public required RenderableSprite[] Sprites { get; init; }

    public required RenderableSector[] Sectors
    {
        get => _sectors;
        init
        {
            _sectors = value;
            _wallFrames.PrepareMapWalls(value);  // the render threads must not be the first to touch a wall
            _mirrors = new MirroredSectorTable(value, _wallFrames);
        }
    }

    public void* Buffer { get; }

    /// <summary>how long the sprites and transparent walls of the last frame took, in <see cref="Stopwatch"/> ticks</summary>
    internal long SpriteStageTicks { get; private set; }

    /// <summary>the walls of the last frame, by portal layer</summary>
    internal LayerWalls LayerWalls { get; } = new();

    /// <summary>the renderer for a map of the given game</summary>
    public static PortalRenderer Create(GameResourceType gameResourceType, RenderableMap map, TextureStore textures, int width, int height)
    {
        return gameResourceType == GameResourceType.Doom ?
            new DoomRenderer(width, height, textures) { Sprites = map.Sprites, Sectors = map.Sectors } :
            new BuildRenderer(width, height, textures) { Sprites = map.Sprites, Sectors = map.Sectors };
    }

    protected PortalRenderer(int width, int height, TextureStore textures, Func<FrameResources, GameRules> createRules)
    {
        _textures = textures;
        _pixelWidth = width;
        _pixelHeight = height;
        _spriteClipper = new SpriteClipper(width, height, _spriteFrames);
        _spriteHelper = new SpriteHelper(width, height, _spriteFrames, _spriteClipper);

        _threadStateA = new RenderThreadState(width, new WallHelper(width, height, _wallFrames));
        _threadStateB = new RenderThreadState(width, new WallHelper(width, height, _wallFrames));
        _worker = new RenderWorker(RenderQueuedSectorsOnWorker);

        _columns = new ColumnBuffers(width);
        // a row more than is shown, so that there is room past the end of the last one
        _screenPool = AlignedMemoryPool.GeneratePool(width * (height + 1), 1);
        Buffer = _screenPool.GetBucketPtr(0);
        _columnAnglePool = AlignedMemoryPool.GeneratePool(width, 1);
        // the floor renderers load a vector of rows at a time, so there is room to read past the last one
        _rowDistancePool = AlignedMemoryPool.GeneratePool(height + Vector<float>.Count, 1);
        _walls = new WallPass(width, _columns, _wallFrames);

        FrameResources resources = new()
        {
            PixelWidth = width,
            PixelHeight = height,
            Buffer = Buffer,
            Columns = _columns,
            ColumnAngles = _columnAnglePool.GetBucketPtr<float>(0),
            RowDistances = _rowDistancePool.GetBucketPtr<float>(0),
            SpriteCacheMemoryPool = DynamicAlignedMemoryPool.GeneratePool(width, (int)SpriteCachePoolBucket.WindowBottom + 1),
            WallFrames = _wallFrames,
            SpriteFrames = _spriteFrames,
            Textures = _textures
        };
        GameRules rules = createRules(resources);
        _window = new RenderWindowPass(resources);
        _flats = new FlatPass(resources, rules);
        _skybox = new SkyboxPass(resources, rules);
        _wallDraw = new WallDrawPass(resources, _walls, _skybox);
        _spritePass = new SpritePass(resources, rules);
        _spriteCachePool = resources.SpriteCacheMemoryPool;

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

    [MemberNotNull(nameof(_playerStateSnapshot))]
    public void* DrawFrame(PlayerFrame playerStateSnapshot)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        playerStateSnapshot.CopyTo(_eye);
        EyePlacement.KeepOffWalls(_eye, Sectors);
        _playerStateSnapshot = _eye;

        DrawScreen(_eye);

        return this.Buffer;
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

    private void DrawScreen(PlayerFrame player)
    {
        try
        {
            BeginFrame(player);
            DrawSectors(player);
        }
        catch
        {
            // the mirrored copies are kept between frames, and a failed frame can leave them half built
            _mirrors.Reset();
            throw;
        }
    }

    // drops what the last frame left behind, whether it was completed or not
    private void BeginFrame(PlayerFrame player)
    {
        _sectorRenderQueue.Clear();
        _renderedSectors.Clear();
        _transparentWalls.Clear();
        LayerWalls.Clear();

        _neighbors.Reset();
        _parentWalls.ClearAndOptimize();
        _threadStateA.ResetFrame();
        _threadStateB.ResetFrame();

        _frame++;
        _mirrors.BeginFrame();
        _spriteHelper.ResetFrame();
        _spritePass.BeginFrame(player);
        _flats.BeginFrame(player);

        _columns.Reset(_pixelHeight);
    }

    private void DrawSectors(PlayerFrame player)
    {
        NeighborsToRender initialNeighbor = _neighbors.GetOrCreate();
        initialNeighbor.Initialize(_mirrors.Table[player.Sector]);
        _sectorRenderQueue.Add(initialNeighbor);

        _ = _renderedSectors.Add(player.Sector);

        int renderDepth = 0;

        do
        {
            // 1. Render the sectors of this depth, which returns the portals leading to the next one
            List<RenderablePortalWall> neighborsForDepth = DrawScreenStep(player);

            // 2. Keep this depth's render window to clip its sprites with
            _spritePass.CacheWindowsForSpriteRendering(renderDepth);

            // 3. Queue the transparent walls. The queue is drawn in reverse, and each depth's go behind its sprites.
            foreach (RenderablePortalWall renderableWall in neighborsForDepth)
            {
                Debug.Assert(renderableWall.Wall.Neighbor != null);

                if (renderableWall.IsPortalWithMiddleTexture)
                {
                    _transparentWalls.Add(new TransparentWall(renderableWall.Wall, renderDepth,
                        renderableWall.XLeft, renderableWall.XRight, renderableWall.Offset));
                }
            }

            // 4. Enqueue the sectors behind the portals for the next depth
            foreach (RenderablePortalWall renderableWall in neighborsForDepth)
            {
                RenderableWall neighborWall = renderableWall.Wall;

                Debug.Assert(neighborWall.Neighbor != null);

                // looking through a mirror leads into a copy of the sector
                RenderableSector? neighborSector = _mirrors.EnterNeighbor(neighborWall);

                if (neighborSector is null)
                {
                    // nothing to enter, so close its columns or the sprites behind it would be drawn over it
                    LayerWalls.CloseInLastLayer(renderableWall.XLeft);
                    continue;
                }

                var pool = _parentWalls.Request(renderableWall.ParentWalls.Count + 1);
                renderableWall.ParentWalls.CopyTo(pool);
                pool.AsSpan()[^1] = renderableWall.Wall;

                // sprites of real sectors are only drawn for the real view. Mirrored copies get their own sprites.
                if (neighborSector.Definition.Mirror is null)
                {
                    _ = _renderedSectors.Add(neighborSector.Id);
                }

                NeighborsToRender neighborToRender = _neighbors.GetOrCreate();
                neighborToRender.Initialize(pool, renderableWall, neighborSector);

                Debug.Assert(renderableWall.XLeft <= renderableWall.XRight);

                _sectorRenderQueue.Add(neighborToRender);
            }

            if (_walls.NewDepth() == RenderColumnStatus.FinishedRendering)
            {
                break;
            }
        }
        while (_sectorRenderQueue.Count > 0 && ++renderDepth < EngineConstants.MaxRenderDepth);

        long spriteStageStart = Stopwatch.GetTimestamp();
        RenderSpritesAndTransparentWalls(player);
        SpriteStageTicks = Stopwatch.GetTimestamp() - spriteStageStart;
    }

    /// <summary>
    /// Draw all current sectors (one wall at a time) and return the next set of portal walls to draw.
    /// Splits <see cref="_sectorRenderQueue"/> across thread A (this thread, inline) and thread B (the
    /// dedicated <see cref="RenderWorker"/>) via <see cref="PartitionSectorQueue"/>.
    /// </summary>
    /// <param name="player">Player information</param>
    /// <returns>Set of portal walls to render next</returns>
    private List<RenderablePortalWall> DrawScreenStep(PlayerFrame player)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        _threadStateA.NeighborsForDepth.Clear();
        _threadStateB.NeighborsForDepth.Clear();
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
            Span<NeighborsToRender> queueA = CollectionsMarshal.AsSpan(_threadStateA.SectorQueue);
            for (int s = 0; s < queueA.Length; s++)
            {
                ProcessSectorEntry(queueA[s], player, sectors, _threadStateA);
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

        _threadStateA.NeighborsForDepth.AddRange(_threadStateB.NeighborsForDepth);
        LayerWalls.AddLayer(_threadStateA.Walls, _threadStateB.Walls);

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

        _partitioner.Partition(queue, _threadStateA.SectorQueue, _threadStateB.SectorQueue);
    }

    // runs on the worker thread. Sectors in the second queue are rendered with their own thread state.
    private void RenderQueuedSectorsOnWorker()
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
        Span<NeighborsToRender> queueB = CollectionsMarshal.AsSpan(_threadStateB.SectorQueue);

        for (int s = 0; s < queueB.Length; s++)
        {
            ProcessSectorEntry(queueB[s], _playerStateSnapshot!, sectors, _threadStateB);
        }
    }

    /// <summary>
    /// Process one queued sector: cull/sort its walls, compute its render window, and draw its
    /// floor/ceiling/walls, appending any resulting portal walls to <paramref name="state"/>'s output list.
    /// Called from both thread A (inline) and thread B (<see cref="RenderQueuedSectorsOnWorker"/>) against their
    /// own <see cref="RenderThreadState"/>, never against each other's.
    /// It needs no lock because <see cref="SectorQueuePartitioner"/> keeps a sector object on one thread per depth,
    /// and a sector only writes the cached state of its own walls.
    /// </summary>
    private void ProcessSectorEntry(
        NeighborsToRender sectorInfo, PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors, RenderThreadState state)
    {
        RenderableSector sector = sectorInfo.Sector;
        ReadOnlySpan<RenderableWall> parentWalls = sectorInfo.ParentWalls;
        Span<RenderableWall> walls;

        WallHelper wallHelper = state.WallHelper;

        wallHelper.CalculateNeighborSlopeReferences(player, sectors, sector);

        // 1. Filter out walls outside the player's view and sort them closest to furthest
        walls = wallHelper.DetermineWallsToRender(sector, parentWalls, sectorInfo, player, _frame);

        // 2. Determine where ceiling, floor, and walls start and end
        (RenderColumnStatus sectorStatus, int sectorFromX, int sectorToX) =
            _window.CalculateSectorWindow(sectorInfo, sectors, sector, state.RenderableWalls, state.PortalWalls, walls);

        // 3. Nothing to render, bail early
        if (sectorStatus == default || state.RenderableWalls.Count == 0)
        {
            return;
        }

        // 4. Render Floors, Ceilings, and Walls
        RenderSector(player, sector, sectorFromX, sectorToX, sectorStatus, sectorInfo.ParentWalls, state);
    }

    // the portals that lead on are added to the thread's neighbors for the next depth
    private void RenderSector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        RenderColumnStatus sectorStatus,
        ArraySegment<RenderableWall> parentWalls,
        RenderThreadState state)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
        List<RenderablePortalWall> renderableWalls = state.RenderableWalls;
        ColumnScratch scratch = state.Scratch;

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderFloor))
        {
            if (sector.FloorTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxFloorVector(player, sector, sectorFromX, sectorToX, scratch);
            }
            else
            {
                _flats.RenderFloorVector(player, sector, sectorFromX, sectorToX, scratch);
            }
        }

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderCeiling))
        {
            if (sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxVector(player, sector, sectorFromX, sectorToX, scratch);
            }
            else
            {
                _flats.RenderCeilingVector(player, sector, sectorFromX, sectorToX, scratch);
            }
        }

        bool canRenderWalls = sectorStatus.HasFlag(RenderColumnStatus.CanRenderWall);

        for (int s = 0; s < renderableWalls.Count; s++)
        {
            RenderablePortalWall renderableWall = renderableWalls[s];
            bool leadsOn = false;

            if (canRenderWalls && renderableWall.RenderColumnStatus.HasFlag(RenderColumnStatus.CanRenderWall))
            {
                RenderableWall wall = renderableWall.Wall;

                bool wallDrawn = wall.IsPortal ?
                    _wallDraw.DrawPortalWall(player, sectors, renderableWall, scratch) :
                    _wallDraw.DrawBasicWall(player, renderableWall, scratch);

                if (wall.IsOneWay)
                {
                    _wallDraw.DrawOneWayWall(renderableWall, scratch);
                }

                leadsOn = wallDrawn && wall.IsPortal && !wall.IsOneWay;

                if (leadsOn)
                {
                    renderableWall.ParentWalls = parentWalls;  // so the next depth does not render them again
                    state.NeighborsForDepth.Add(renderableWall);
                }
            }

            RecordWall(state.Walls, renderableWall, leadsOn);
        }

        _walls.CalculateNewFloorCeiling(sectorFromX, sectorToX);
    }

    // a wall that does not lead on hides what is behind it
    private void RecordWall(List<LayerWall> layerWalls, RenderablePortalWall renderableWall, bool leadsOn)
    {
        RenderableWall wall = renderableWall.Wall;
        ref readonly WallFrame frame = ref _wallFrames.For(wall);

        layerWalls.Add(LayerWall.FromLine(renderableWall.XLeft, renderableWall.XRight, frame.R1, frame.R2, !leadsOn,
            wall.Sector.Definition.MirrorViewId));
    }

    private void RenderSpritesAndTransparentWalls(PlayerFrame player)
    {
        CollectSprites(player);
        DrawBackToFront();
    }

    // the sprites of the real view, then those of each mirrored view, which are copies
    private void CollectSprites(PlayerFrame player)
    {
        _spriteHelper.BeginFrame(LayerWalls, player.Yaw);
        _ = _spriteHelper.AddView(player, Sprites, Sectors, _renderedSectors, null);

        for (int v = 0; v < _mirrors.FrameViews.Count; v++)
        {
            _ = _spriteHelper.AddView(player, Sprites, Sectors, _mirrors.FrameSectorIds[v], _mirrors.FrameViews[v]);
        }
    }

    // far to near: the transparent walls of each depth, then its sprites
    private void DrawBackToFront()
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
        ReadOnlySpan<TransparentWall> walls = CollectionsMarshal.AsSpan(_transparentWalls);
        int w = walls.Length - 1;
        ColumnScratch scratch = _threadStateA.Scratch;  // drawn on the calling thread

        for (int depth = LayerWalls.LayerCount - 1; depth >= 0; depth--)
        {
            while (w >= 0 && walls[w].Depth == depth)
            {
                _spritePass.DrawTransparentWall(sectors, walls[w--], scratch);
            }

            foreach (RenderableSprite sprite in _spriteHelper.Layer(depth))
            {
                _spritePass.DrawSprite(sectors, sprite, depth, _spriteClipper, scratch);
            }
        }
    }
}
