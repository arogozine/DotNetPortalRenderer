using RenderingEngine.Snapshot;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// determines which sprites each portal layer draws, and in which order.
/// AI Assisted.
/// </summary>
internal sealed class SpriteCollector
{
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteTransform _transform;
    private readonly SpriteCuller _culler;
    private readonly SpriteSectorVisibility _visibility;
    private readonly SpriteProjection _projection;
    private readonly SpriteClipper _clipper;
    private readonly SpriteDepthSorter _sorter;

    private readonly SpriteLayers _layers = new();
    private readonly List<SpriteInstance> _visible = [];

    public SpriteCollector(FrameResources resources, SpriteClipper clipper)
    {
        _frames = resources.SpriteFrames;
        _transform = new SpriteTransform(_frames, resources.Textures.SpriteViews);
        _culler = new SpriteCuller(resources.PixelHeight, resources.Strip);
        _visibility = new SpriteSectorVisibility();
        _projection = new SpriteProjection(resources.PixelWidth, resources.PixelHeight);
        _clipper = clipper;
        _sorter = new SpriteDepthSorter(_frames);
    }

    /// <summary>the sprites of a portal layer, in drawing order</summary>
    public ReadOnlySpan<SpriteInstance> Layer(int layer) => _layers[layer];

    // the copies made for mirrored views are not valid afterwards
    public void ResetFrame() => _transform.ResetFrame();

    /// <param name="layerWalls">the walls of the frame, which hide the sprites behind them</param>
    public void BeginFrame(LayerWalls layerWalls, float yaw)
    {
        _layers.Clear(layerWalls.LayerCount);
        _clipper.BeginFrame(layerWalls, yaw);
    }

    /// <summary>
    /// adds the sprites seen in one view to the layers. A layer draws the views in the order they were added.
    /// </summary>
    /// <param name="viewSectorIds">ids of the sectors that were drawn in the view</param>
    /// <param name="view">a mirrored view, whose sprites are copies. Null for the player's own view.</param>
    /// <returns>the sprites of the view that can be seen, in drawing order. Valid until the next call.</returns>
    public ReadOnlySpan<SpriteInstance> AddView(in FrameContext frame, SectorSet viewSectorIds, MirrorView? view)
    {
        _visible.Clear();

        if (viewSectorIds.Count == 0)
        {
            return [];
        }

        ReadOnlySpan<MapSector> sectors = frame.Sectors.Geometry;
        ReadOnlySpan<SpriteState> states = frame.Sprites.AsSpan(0, frame.SpriteCount);
        SpriteCamera camera = new(in frame.Eye, frame.AnimationSeconds, view);
        SpriteSectorVisibility.Bounds bounds = SpriteSectorVisibility.BoundsOf(sectors, viewSectorIds);
        _clipper.BeginView(view);

        for (int i = 0; i < states.Length; i++)
        {
            ref readonly SpriteState state = ref states[i];

            // what only needs the map goes first, so that nothing is prepared for most of the sprites
            if (!state.Visible || state.SectorId < 0 ||
                !SpriteSectorVisibility.MayReach(in state, _transform.WidestView(state.Sprite), in bounds, viewSectorIds, camera.BillboardAxis) ||
                SpriteCuller.IsBehind(in state, in camera))
            {
                continue;
            }

            SpriteInstance placed = _transform.Place(i, in state, in camera);
            ref SpriteFrame spriteFrame = ref _frames.For(placed);

            if (!SpriteCuller.IsInView(in spriteFrame, in camera))
            {
                continue;
            }

            Project(placed, ref spriteFrame, in frame.Sectors.StateOf(sectors[state.SectorId]), state.Height, in frame.Eye);

            // following the portals costs more than the projection, so it comes last
            if (!_culler.IsOnScreen(in spriteFrame) ||
                !_visibility.IsVisible(in state, in spriteFrame, sectors, viewSectorIds, camera.BillboardAxis))
            {
                continue;
            }

            // hidden sprites are not sorted
            if (_clipper.Clip(placed))
            {
                _visible.Add(placed);
            }
        }

        Span<SpriteInstance> visible = CollectionsMarshal.AsSpan(_visible);
        _sorter.Sort(visible);

        foreach (SpriteInstance sprite in visible)
        {
            ref readonly SpriteFrame spriteFrame = ref _frames.For(sprite);
            _layers.Add(sprite, spriteFrame.NearLayer, spriteFrame.FarLayer);
        }

        return visible;
    }

    /// <param name="height">the height of the sprite above the floor of <paramref name="sector"/></param>
    private void Project(SpriteInstance placed, ref SpriteFrame frame, in SectorState sector, float height, in Eye eye)
    {
        float yFloor = sector.Floor - eye.Z + height;

        if (frame.Sprite is MapFloorSprite floorSprite)
        {
            _projection.CalculateFloorPlane(floorSprite, ref frame, ref _frames.Outline(placed), yFloor, eye.Yaw);
        }
        else
        {
            // a face sprite's offset follows the tile it shows. A wall sprite has its offset from loading.
            if (frame.Sprite is not MapWallSprite)
            {
                yFloor += frame.Texture.GetSpriteOffsets().Y;
            }

            _projection.CalculateSpritePlane(ref frame, yFloor, eye.Yaw);
        }
    }
}
