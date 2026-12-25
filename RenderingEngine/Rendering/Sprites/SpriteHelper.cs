using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// determines which sprites can be seen, in drawing order.
/// AI Assisted.
/// </summary>
internal sealed class SpriteHelper
{
    private readonly RenderContext _context;
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteTransform _transform;
    private readonly SpriteCuller _culler;
    private readonly SpriteSectorVisibility _visibility;
    private readonly SpriteProjection _projection;
    private readonly SpriteDistanceCalculator _distances;
    private readonly SpriteDepthSorter _sorter;

    public SpriteHelper(int width, int height, AssetStore assets, RenderContext context)
    {
        _context = context;
        _frames = context.SpriteFrames;
        _transform = new SpriteTransform(context);
        _culler = new SpriteCuller(width, height, _frames);
        _visibility = new SpriteSectorVisibility(_frames);
        _projection = new SpriteProjection(width, height, assets);
        _distances = new SpriteDistanceCalculator(width, _frames);
        _sorter = new SpriteDepthSorter(_frames);
    }

    public Span<RenderableSprite> GetSpritesForPlayer(PlayerFrame player,
        Span<RenderableSprite> sprites,
        ReadOnlySpan<RenderableSector> sectors,
        IReadOnlySet<int> renderedSectors)
    {
        Span<RenderableSprite> rotatedSprites = _transform.RotateSprites(sprites, player);

        rotatedSprites = _culler.FilterOutSpritesBehindPlayer(rotatedSprites);
        rotatedSprites = SpriteCuller.FilterOutSpritesWithoutSector(rotatedSprites);
        rotatedSprites = _visibility.FilterOutSpritesInHiddenSectors(rotatedSprites, sectors, renderedSectors,
            BillboardAxis(player));

        return GetSpritesForPlayerShared(player, rotatedSprites, sectors);
    }

    /// <summary>
    /// copies the sprites that reach into the sectors seen through <paramref name="view"/> and moves the copies into the view.
    /// Follows <see cref="GetSpritesForPlayer"/>, which brings the sprites' frames up to date.
    /// </summary>
    public ArraySegment<RenderableSprite> GetMirroredSprites(PlayerFrame player, Span<RenderableSprite> sprites,
        RenderableSector[] sectors, MirrorView view, IReadOnlySet<int> viewSectorIds)
    {
        if (viewSectorIds.Count == 0)
        {
            return ArraySegment<RenderableSprite>.Empty;
        }

        ArraySegment<RenderableSprite> mirrored = _context.MirroredSpriteArrayPool.Request(sprites.Length);
        Span<RenderableSprite> mirroredSpan = mirrored.AsSpan();
        Vector2 billboardAxis = Vector2.TransformNormal(BillboardAxis(player), view.InverseTransform);

        SpriteSectorVisibility.Bounds bounds = SpriteSectorVisibility.BoundsOf(sectors, viewSectorIds);

        int count = 0;
        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];

            if (!_visibility.MayReach(sprite, in bounds, viewSectorIds, billboardAxis))
            {
                continue;
            }

            RenderableSprite copy = _transform.CreateMirroredCopy(sprite, player, view);

            // following the portals costs the most, so it is left for the copies that are in front of the player
            if (_culler.IsInView(copy) && _visibility.IsVisible(sprite, sectors, viewSectorIds, billboardAxis))
            {
                mirroredSpan[count++] = copy;
            }
        }

        Span<RenderableSprite> rotatedSprites = GetSpritesForPlayerShared(player, mirroredSpan[..count], sectors);

        return mirrored.Slice(0, rotatedSprites.Length);
    }

    // screen x as a direction in the map
    private static Vector2 BillboardAxis(PlayerFrame player) => new(player.Sin, -player.Cos);

    private Span<RenderableSprite> GetSpritesForPlayerShared(PlayerFrame player, Span<RenderableSprite> rotatedSprites,
        ReadOnlySpan<RenderableSector> sectors)
    {
        float yaw = player.Yaw;
        float pz = player.Z;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            RenderableSector sector = sectors[sprite.SectorId];
            float yFloor = sector.Floor - pz + sprite.Height;

            if (sprite is RenderableFloorSprite floorSprite)
            {
                _projection.CalculateFloorPlane(floorSprite, ref frame, ref _frames.Outline(floorSprite), yFloor, yaw);
            }
            else
            {
                _projection.CalculateSpritePlane(sprite, ref frame, yFloor, yaw);
            }
        }

        rotatedSprites = _culler.FilterOutNonIntersectingSprites(rotatedSprites);
        _distances.AssignDistance(rotatedSprites);
        _sorter.Sort(rotatedSprites);

        return rotatedSprites;
    }

    public List<RenderableSprite> FilterOutSpritesOutsideLayer(scoped ReadOnlySpan<RenderableSprite> rotatedSprites, int layer)
    {
        return _culler.FilterOutSpritesOutsideLayer(rotatedSprites, layer);
    }
}
