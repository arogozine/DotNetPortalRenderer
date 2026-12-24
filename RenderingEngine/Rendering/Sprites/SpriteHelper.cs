using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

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
    private readonly SpriteProjection _projection;
    private readonly SpriteDistanceCalculator _distances;
    private readonly SpriteDepthSorter _sorter;

    public SpriteHelper(int width, int height, AssetStore assets, RenderContext context)
    {
        _context = context;
        _frames = context.SpriteFrames;
        _transform = new SpriteTransform(context);
        _culler = new SpriteCuller(width, height, _frames);
        _projection = new SpriteProjection(width, height, assets);
        _distances = new SpriteDistanceCalculator(width, _frames);
        _sorter = new SpriteDepthSorter(_frames);
    }

    public Span<RenderableSprite> GetSpritesForPlayer(PlayerFrame player, Span<RenderableSprite> sprites,
        RenderableSector[] sectors)
    {
        Span<RenderableSprite> rotatedSprites = _transform.RotateSprites(sprites, player);

        return GetSpritesForPlayerShared(player, rotatedSprites, sectors);
    }

    /// <summary>
    /// copies the sprites that stand in the sectors seen through <paramref name="view"/> and moves the copies into the view
    /// </summary>
    public Tooling.ArraySegment<RenderableSprite> GetMirroredSprites(PlayerFrame player, Span<RenderableSprite> sprites,
        RenderableSector[] sectors, MirrorView view, IReadOnlySet<int> viewSectorIds)
    {
        if (viewSectorIds.Count == 0)
        {
            return Tooling.ArraySegment<RenderableSprite>.Empty;
        }

        Tooling.ArraySegment<RenderableSprite> mirrored = _context.MirroredSpriteArrayPool.Request(sprites.Length);
        Span<RenderableSprite> mirroredSpan = mirrored.AsSpan();

        int count = 0;
        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];

            if (viewSectorIds.Contains(sprite.SectorId))
            {
                mirroredSpan[count++] = _transform.CreateMirroredCopy(sprite, player, view);
            }
        }

        Span<RenderableSprite> rotatedSprites = GetSpritesForPlayerShared(player, mirroredSpan[..count], sectors);

        return mirrored.Slice(0, rotatedSprites.Length);
    }

    private Span<RenderableSprite> GetSpritesForPlayerShared(PlayerFrame player, Span<RenderableSprite> rotatedSprites,
        RenderableSector[] sectors)
    {
        rotatedSprites = _culler.FilterOutSpritesBehindPlayer(rotatedSprites);
        rotatedSprites = SpriteCuller.FilterOutSpritesWithoutSector(rotatedSprites);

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

    public List<RenderableSprite> FilterOutSpritesOutsideDepth(
        scoped Span<RenderableSprite> rotatedSprites,
        IReadOnlySet<int> sectors,
        Span<float> maxDepth, Span<float> minDepth)
    {
        return _culler.FilterOutSpritesOutsideDepth(rotatedSprites, sectors, maxDepth, minDepth);
    }
}
