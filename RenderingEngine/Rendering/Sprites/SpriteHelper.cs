using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// determines which sprites each portal layer draws, and in which order.
/// AI Assisted.
/// </summary>
internal sealed class SpriteHelper
{
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteTransform _transform;
    private readonly SpriteCuller _culler;
    private readonly SpriteSectorVisibility _visibility;
    private readonly SpriteProjection _projection;
    private readonly SpriteClipper _clipper;
    private readonly SpriteDepthSorter _sorter;

    private readonly SpriteLayers _layers = new();
    private readonly List<RenderableSprite> _visible = [];

    public SpriteHelper(int width, int height, AssetStore assets, SpriteFrameBuffer frames, SpriteClipper clipper)
    {
        _frames = frames;
        _transform = new SpriteTransform(frames);
        _culler = new SpriteCuller(width, height);
        _visibility = new SpriteSectorVisibility(_frames);
        _projection = new SpriteProjection(width, height, assets);
        _clipper = clipper;
        _sorter = new SpriteDepthSorter(_frames);
    }

    /// <summary>the sprites of a portal layer, in drawing order</summary>
    public ReadOnlySpan<RenderableSprite> Layer(int layer) => _layers[layer];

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
    public ReadOnlySpan<RenderableSprite> AddView(PlayerFrame player, ReadOnlySpan<RenderableSprite> sprites,
        ReadOnlySpan<RenderableSector> sectors, IReadOnlySet<int> viewSectorIds, MirrorView? view)
    {
        _visible.Clear();

        if (viewSectorIds.Count == 0)
        {
            return [];
        }

        SpriteCamera camera = new(player, view);
        SpriteSectorVisibility.Bounds bounds = SpriteSectorVisibility.BoundsOf(sectors, viewSectorIds);
        _clipper.BeginView(view);

        foreach (RenderableSprite sprite in sprites)
        {
            // what only needs the map goes first, so that nothing is prepared for most of the sprites
            if (sprite.SectorId < 0 ||
                !SpriteSectorVisibility.MayReach(sprite, _transform.WidestView(sprite.Sprite), in bounds, viewSectorIds, camera.BillboardAxis) ||
                SpriteCuller.IsBehind(sprite, in camera))
            {
                continue;
            }

            RenderableSprite placed = _transform.Place(sprite, in camera);
            ref SpriteFrame frame = ref _frames.For(placed);

            // following the portals costs more than the view cone, so it comes second
            if (!SpriteCuller.IsInView(placed, in frame, in camera) ||
                !_visibility.IsVisible(placed, sectors, viewSectorIds, camera.BillboardAxis))
            {
                continue;
            }

            Project(placed, ref frame, sectors[placed.SectorId], player);

            if (!_culler.IsOnScreen(placed, in frame))
            {
                continue;
            }

            // hidden sprites are not sorted
            if (_clipper.Clip(placed))
            {
                _visible.Add(placed);
            }
        }

        Span<RenderableSprite> visible = CollectionsMarshal.AsSpan(_visible);
        _sorter.Sort(visible);

        foreach (RenderableSprite sprite in visible)
        {
            ref readonly SpriteFrame frame = ref _frames.For(sprite);
            _layers.Add(sprite, frame.NearLayer, frame.FarLayer);
        }

        return visible;
    }

    private void Project(RenderableSprite sprite, ref SpriteFrame frame, RenderableSector sector, PlayerFrame player)
    {
        float yFloor = sector.Floor - player.Z + sprite.Height;

        if (sprite is RenderableFloorSprite floorSprite)
        {
            _projection.CalculateFloorPlane(floorSprite, ref frame, ref _frames.Outline(floorSprite), yFloor, player.Yaw);
        }
        else
        {
            // a face sprite's offset follows the tile it shows. A wall sprite has its offset from loading.
            if (sprite is RenderableBasicSprite)
            {
                yFloor += frame.Texture.GetSpriteOffsets().Y;
            }

            _projection.CalculateSpritePlane(sprite, ref frame, yFloor, player.Yaw);
        }
    }
}
