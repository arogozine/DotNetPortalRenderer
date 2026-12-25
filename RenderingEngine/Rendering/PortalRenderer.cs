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
    private readonly AlignedMemoryPool _memoryPool;
    private readonly AlignedMemoryPool _rowDistancePool;
    private readonly DynamicAlignedMemoryPool _spriteCachePool;

    // object pools and per-view state shared by the passes
    private readonly RenderContext _context = new();

    // walls and flats
    private readonly (WallHelper A, WallHelper B) _wallHelper;  // one for each render thread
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

    // per-frame collections, reused to avoid allocations
    private readonly List<NeighborsToRender> _sectorRenderQueue = [];
    private readonly HashSet<int> _renderedSectors = [];
    private readonly List<RenderWindowSnapshot> _transparentWalls = [];  // and the sprite layers between them
    private readonly List<ArraySegment<RenderableSprite>> _mirroredSprites = [];

    private bool _disposed;

    public required RenderableSprite[] Sprites { get; init; }

    public required RenderableSector[] Sectors
    {
        get => _sectors;
        init
        {
            _sectors = value;
            _context.WallFrames.PrepareMapWalls(value);  // the render threads must not be the first to touch a wall
            _mirrors = new MirroredSectorTable(value, _context.WallFrames);
        }
    }

    public void* Buffer { get; }

    /// <summary>the walls of the last frame, by portal layer</summary>
    internal LayerWalls LayerWalls { get; } = new();

    protected PortalRenderer(int width, int height, AssetStore assets, TextureStore textures, Func<FrameResources, GameRules> createRules)
    {
        _textures = textures;
        _pixelWidth = width;
        _pixelHeight = height;
        _spriteHelper = new SpriteHelper(width, height, assets, _context);
        _spriteClipper = new SpriteClipper(width, height, _context.SpriteFrames);
        _wallHelper = (new WallHelper(width, height, _context), new WallHelper(width, height, _context));

        _threadStateA = new RenderThreadState { UsePrimaryTempBuckets = true };
        _threadStateB = new RenderThreadState { UsePrimaryTempBuckets = false };
        _worker = new RenderWorker(RenderQueuedSectorsOnWorker);

        _memoryPool = AlignedMemoryPool.GeneratePool(width, (int)MemoryPoolBucket.Buffer + height + 1);
        Buffer = _memoryPool.GetBucketPtr(MemoryPoolBucket.Buffer);
        // the floor renderers load a vector of rows at a time, so there is room to read past the last one
        _rowDistancePool = AlignedMemoryPool.GeneratePool(height + Vector<float>.Count, 1);
        _walls = new WallPass(width, _memoryPool, _context);

        FrameResources resources = new()
        {
            PixelWidth = width,
            PixelHeight = height,
            Buffer = Buffer,
            MemoryPool = _memoryPool,
            RowDistances = (float*)_rowDistancePool.GetBucketPtr(0),
            SpriteCacheMemoryPool = DynamicAlignedMemoryPool.GeneratePool(width, (int)SpriteCachePoolBucket.WallEnd + 1),
            Context = _context,
            Textures = _textures,
            Assets = assets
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
        float* angleCache = _memoryPool.GetBucketPtr<float>(MemoryPoolBucket.AngleCache);

        int width = this._pixelWidth;

        float cameraWidthIncr = 2.0f / width;
        float cameraRay = -EngineConstants.CameraPlaneX;

        for (int x = 0; x < width; x++, cameraRay += cameraWidthIncr)
        {
            angleCache[x] = MathF.Atan(cameraRay);
        }
    }

    /// <summary>
    /// Precache Row Distances for Floor and Ceiling Rendering
    /// </summary>
    private void GenerateCache()
    {
        float* rowDistances = (float*)_rowDistancePool.GetBucketPtr(0);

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
        _memoryPool.Dispose();
        _rowDistancePool.Dispose();
        _spriteCachePool.Dispose();
    }

    // a frame that fails must not leave anything behind for the next one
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
            _context.Clear();

            if (!completed)
            {
                _mirrors.Reset();
            }
        }
    }

    private void DrawSectors(PlayerFrame player)
    {
        _spritePass.BeginFrame(player);

        _flats.BeginFrame(player);

        _frame++;
        _mirrors.BeginFrame();
        LayerWalls.Clear();

        NewRender();

        NeighborsToRender initialNeighbor = _context.NeighborsToRender.GetOrCreate();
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

            // 3. Queue this depth's sprite layer. It is drawn after all the walls were rendered.
            var spriteSnapShot = _context.RenderWindowSpriteSnapshot.GetOrCreate(renderDepth);
            {
                spriteSnapShot.Depth = renderDepth;
                spriteSnapShot.XLeft = 0;
                spriteSnapShot.XRight = _pixelWidth;
                spriteSnapShot.RenderDepth = renderDepth;
            }
            _transparentWalls.Add(spriteSnapShot);

            // 4. Queue the transparent walls. The queue is drawn in reverse, so they go behind the sprite layer.
            foreach (RenderablePortalWall renderableWall in neighborsForDepth)
            {
                Debug.Assert(renderableWall.Wall.Neighbor != null);

                if (renderableWall.IsPortalWithMiddleTexture)
                {
                    var snapShot = _context.RenderWindowWallSnapshot.GetOrCreate();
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

            // 5. Enqueue the sectors behind the portals for the next depth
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

                var pool = _context.RotatedWallArrayPool.Request(renderableWall.ParentWalls.Count + 1);
                renderableWall.ParentWalls.CopyTo(pool);
                pool.AsSpan()[^1] = renderableWall.Wall;

                // sprites of real sectors are only drawn for the real view. Mirrored copies get their own sprites.
                if (neighborSector.Definition.Mirror is null)
                {
                    _ = _renderedSectors.Add(neighborSector.Id);
                }

                NeighborsToRender neighborToRender = _context.NeighborsToRender.GetOrCreate();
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

        RenderSpritesAndTransparentWalls(player);
    }

    private void NewRender()
    {
        Span<RenderColumnStatus> status = _memoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        Span<int> floorEnd = _memoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);
        Span<int> wallEndSloped = _memoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);

        status.Fill(RenderColumnStatus.NewRender);
        floorEnd.Fill(_pixelHeight);
        wallEndSloped.Fill(_pixelHeight);

        _memoryPool.ClearBuckets(
            MemoryPoolBucket.PortalFrom, MemoryPoolBucket.PortalFromClamped,
            MemoryPoolBucket.PortalTo, MemoryPoolBucket.PortalToClamped,
            MemoryPoolBucket.CeilingStart,
            MemoryPoolBucket.TextureYIncrement, MemoryPoolBucket.StartingYTexturePosition);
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

        SectorQueuePartitioner.Partition(queue, _threadStateA.SectorQueue, _threadStateB.SectorQueue);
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

        WallHelper wallHelper = state.UsePrimaryTempBuckets ? _wallHelper.A : _wallHelper.B;

        wallHelper.CalculateNeighborSlopeReferences(player, sectors, sector);

        // 1. Filter out walls outside the player's view and sort them closest to furthest
        walls = wallHelper.DetermineWallsToRender(sector, parentWalls, sectorInfo, player, _frame);

        // 2. Determine where ceiling, floor, and walls start and end
        (RenderColumnStatus sectorStatus, int sectorFromX, int sectorToX) =
            _window.CalculateSectorWindow(sectorInfo, sectors, sector, state.RenderableWalls, walls);

        // 3. Nothing to render, bail early
        if (sectorStatus == default || state.RenderableWalls.Count == 0)
        {
            return;
        }

        // 4. Render Floors, Ceilings, and Walls
        Span<RenderablePortalWall> neighbors = RenderSector(
            player, sector, sectorFromX, sectorToX, state.RenderableWalls, sectorStatus,
            state.UsePrimaryTempBuckets, state.Walls);

        // 5. Keep track of parent walls to avoid rendering them again
        for (int i = 0; i < neighbors.Length; i++)
        {
            neighbors[i].ParentWalls = sectorInfo.ParentWalls;
        }

        state.NeighborsForDepth.AddRange(neighbors);
    }

    private Span<RenderablePortalWall> RenderSector(
        PlayerFrame player,
        RenderableSector sector,
        int sectorFromX, int sectorToX,
        List<RenderablePortalWall> renderableWalls,
        RenderColumnStatus sectorStatus,
        bool usePrimaryTempBuckets,
        List<LayerWall> layerWalls)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderFloor))
        {
            if (sector.FloorTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxFloorVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
            else
            {
                _flats.RenderFloorVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
        }

        if (sectorStatus.HasFlag(RenderColumnStatus.CanRenderCeiling))
        {
            if (sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
            {
                _skybox.RenderSkyboxVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
            else
            {
                _flats.RenderCeilingVector(player, sector, sectorFromX, sectorToX, usePrimaryTempBuckets);
            }
        }

        bool canRenderWalls = sectorStatus.HasFlag(RenderColumnStatus.CanRenderWall);
        Span<RenderablePortalWall> pool = canRenderWalls ? _context.RenderablePortalWall.Request(renderableWalls.Count) : [];

        int j = 0;
        for (int s = 0; s < renderableWalls.Count; s++)
        {
            RenderablePortalWall renderableWall = renderableWalls[s];
            bool leadsOn = false;

            if (canRenderWalls && renderableWall.RenderColumnStatus.HasFlag(RenderColumnStatus.CanRenderWall))
            {
                RenderableWall wall = renderableWall.Wall;

                bool wallDrawn = wall.IsPortal ?
                    _wallDraw.DrawPortalWall(player, sectors, renderableWall, usePrimaryTempBuckets) :
                    _wallDraw.DrawBasicWall(player, renderableWall, usePrimaryTempBuckets);

                leadsOn = wallDrawn && wall.IsPortal;

                if (leadsOn)
                {
                    pool[j++] = renderableWall;
                }
            }

            RecordWall(layerWalls, renderableWall, leadsOn);
        }

        pool = pool[..j];

        _walls.CalculateNewFloorCeiling(sectorFromX, sectorToX);

        return pool;
    }

    // a wall that does not lead on hides what is behind it
    private void RecordWall(List<LayerWall> layerWalls, RenderablePortalWall renderableWall, bool leadsOn)
    {
        RenderableWall wall = renderableWall.Wall;
        ref readonly WallFrame frame = ref _context.WallFrames.For(wall);

        layerWalls.Add(LayerWall.FromLine(renderableWall.XLeft, renderableWall.XRight, frame.R1, frame.R2, !leadsOn,
            wall.Sector.Definition.MirrorViewId));
    }

    private void RenderSpritesAndTransparentWalls(PlayerFrame player)
    {
        Span<RenderableSprite> visibleSprites = _spriteHelper.GetSpritesForPlayer(player, Sprites, Sectors, _renderedSectors);
        CollectMirroredSprites(player);

        ClipSprites(player, visibleSprites);
        DrawBackToFront(player, visibleSprites);
    }

    // sprites of the sectors that were copied for mirrored views are copied and mirrored the same way
    private void CollectMirroredSprites(PlayerFrame player)
    {
        _mirroredSprites.Clear();

        for (int v = 0; v < _mirrors.FrameViews.Count; v++)
        {
            _mirroredSprites.Add(_spriteHelper.GetMirroredSprites(player, Sprites, Sectors, _mirrors.FrameViews[v], _mirrors.FrameSectorIds[v]));
        }
    }

    private void ClipSprites(PlayerFrame player, ReadOnlySpan<RenderableSprite> visibleSprites)
    {
        bool hasSprites = !visibleSprites.IsEmpty;

        for (int v = 0; v < _mirroredSprites.Count; v++)
        {
            hasSprites |= !_mirroredSprites[v].AsSpan().IsEmpty;
        }

        if (!hasSprites)
        {
            return;
        }

        _spriteClipper.BeginFrame(LayerWalls, player.Yaw);
        _spriteClipper.Clip(visibleSprites, LayerWalls, null);

        for (int v = 0; v < _mirroredSprites.Count; v++)
        {
            _spriteClipper.Clip(_mirroredSprites[v].AsSpan(), LayerWalls, _mirrors.FrameViews[v]);
        }
    }

    // transparent walls and sprite layers were queued front to back, so they are drawn in reverse
    private void DrawBackToFront(PlayerFrame player, ReadOnlySpan<RenderableSprite> visibleSprites)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;
        Span<RenderWindowSnapshot> snapshots = CollectionsMarshal.AsSpan(_transparentWalls);

        for (int i = snapshots.Length - 1; i >= 0; i--)
        {
            switch (snapshots[i])
            {
                case RenderWindowWallSnapshot transparentWall:
                    _spritePass.DrawTransparentWall(sectors, transparentWall);
                    break;

                case RenderWindowSpriteSnapshot spriteLayer:
                    DrawSpriteLayer(player, visibleSprites, spriteLayer);

                    for (int v = 0; v < _mirroredSprites.Count; v++)
                    {
                        DrawSpriteLayer(player, _mirroredSprites[v].AsSpan(), spriteLayer);
                    }

                    break;
            }
        }
    }

    private void DrawSpriteLayer(PlayerFrame player, ReadOnlySpan<RenderableSprite> sprites, RenderWindowSpriteSnapshot spriteLayer)
    {
        ReadOnlySpan<RenderableSector> sectors = _mirrors.Table;

        foreach (RenderableSprite sprite in _spriteHelper.FilterOutSpritesOutsideLayer(sprites, spriteLayer.RenderDepth))
        {
            _spritePass.DrawSprite(player, sectors, sprite, spriteLayer, _spriteClipper);
        }
    }
}
