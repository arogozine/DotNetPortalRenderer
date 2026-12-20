using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>AI Assisted: moves sprites into camera space, directly or through a mirror</summary>
internal sealed class SpriteTransform
{
    private readonly RenderContext _context;
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteViewSelector _viewSelector;

    public SpriteTransform(RenderContext context)
    {
        _context = context;
        _frames = context.SpriteFrames;
        _viewSelector = new SpriteViewSelector(_frames);
    }

    /// <summary>
    /// AI Assisted: a copy of <paramref name="s"/> moved into <paramref name="view"/> and rotated relative to the player.
    /// The copies come from object pools, and their view state from the frame buffer's copy arena.
    /// </summary>
    public RenderableSprite CreateMirroredCopy(RenderableSprite s, PlayerFrame player, MirrorView view)
    {
        float pSin = player.Sin;
        float pCos = player.Cos;
        float px = player.X;
        float py = player.Y;
        Matrix3x2 transform = view.Transform;

        _viewSelector.DetermineAngle(s, player);

        ref SpriteFrame source = ref _frames.For(s);
        bool flipped = view.Flipped ? !source.Flipped : source.Flipped;
        Vector2 rotated = Rotate(s.Location);

        if (s is RenderableFloorSprite floorSprite)
        {
            RenderableFloorSprite copy = _context.MirroredFloorSprite.GetOrCreate();
            copy.Sprite = s.Sprite;
            copy.SectorId = s.SectorId;
            copy.Index = _frames.AcquireCopy();

            ref SpriteFrame frame = ref _frames.For(copy);
            frame.CopyViewFrom(in source);
            frame.Rotated = rotated;
            frame.R1 = Rotate(source.PointA);
            frame.R2 = Rotate(source.PointB);
            frame.R3 = Rotate(floorSprite.PointC);
            frame.R4 = Rotate(floorSprite.PointD);
            frame.Flipped = flipped;
            frame.IntersectsView = false;
            return copy;
        }

        if (s is RenderableWallSprite)
        {
            RenderableWallSprite copy = _context.MirroredWallSprite.GetOrCreate();
            copy.Sprite = s.Sprite;
            copy.SectorId = s.SectorId;
            copy.Index = _frames.AcquireCopy();

            ref SpriteFrame frame = ref _frames.For(copy);
            frame.CopyViewFrom(in source);
            frame.Rotated = rotated;
            frame.R1 = Rotate(source.PointA);
            frame.R2 = Rotate(source.PointB);
            frame.Flipped = flipped;
            frame.IntersectsView = false;
            return copy;
        }

        RenderableBasicSprite basicCopy = _context.MirroredBasicSprite.GetOrCreate();
        float textureWidth = source.Texture.Width * (source.Texture.XScale ?? 1f);

        basicCopy.Sprite = s.Sprite;
        basicCopy.SectorId = s.SectorId;
        basicCopy.Index = _frames.AcquireCopy();

        ref SpriteFrame basicFrame = ref _frames.For(basicCopy);
        basicFrame.CopyViewFrom(in source);
        basicFrame.Rotated = rotated;
        basicFrame.R1 = new Vector2(rotated.X - textureWidth / 2, rotated.Y);
        basicFrame.R2 = new Vector2(rotated.X + textureWidth / 2, rotated.Y);
        basicFrame.Flipped = flipped;
        basicFrame.IntersectsView = false;
        return basicCopy;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector2 Rotate(Vector2 p)
        {
            // into the mirrored view, then to face 'up' from the player at (0, 0)
            Vector2 moved = Vector2.Transform(p, transform);
            return Geometry2D.RotateVertex(moved.X, moved.Y, pSin, pCos, px, py);
        }
    }

    private RenderableSprite[] _rotatedSprites = new RenderableSprite[32];

    public Span<RenderableSprite> RotateSprites(scoped ReadOnlySpan<RenderableSprite> sprites, PlayerFrame player)
    {
        if (_rotatedSprites.Length < sprites.Length)
        {
            Array.Resize(ref _rotatedSprites, sprites.Length);
        }

        Span<RenderableSprite> rotatedSprites = _rotatedSprites.AsSpan();
        rotatedSprites.Clear();
        rotatedSprites = rotatedSprites[..sprites.Length];

        float pSin = player.Sin;
        float pCos = player.Cos;
        float px = player.X;
        float py = player.Y;

        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite s = sprites[i];
            RotateSprite(s);
            rotatedSprites[i] = s;
        }

        return rotatedSprites;

        void RotateSprite(RenderableSprite s)
        {
            ref SpriteFrame frame = ref _frames.For(s);
            GameTextureInfo texture = frame.Texture;

            Vector2 rotated = RotateVertex(s.Location);

            _viewSelector.DetermineAngle(s, player);

            if (s is RenderableFloorSprite floorSprite)
            {
                Vector2 r1 = Geometry2D.RotateVertex(frame.PointA, pSin, pCos, px, py);
                Vector2 r2 = Geometry2D.RotateVertex(frame.PointB, pSin, pCos, px, py);
                Vector2 r3 = Geometry2D.RotateVertex(floorSprite.PointC, pSin, pCos, px, py);
                Vector2 r4 = Geometry2D.RotateVertex(floorSprite.PointD, pSin, pCos, px, py);

                frame.Rotated = rotated;
                frame.R1 = r1;
                frame.R2 = r2;
                frame.R3 = r3;
                frame.R4 = r4;
                frame.Flipped = false;
            }
            else if (s is RenderableWallSprite wallSprite)
            {
                Vector2 r1 = RotateVertex(frame.PointA);
                Vector2 r2 = RotateVertex(frame.PointB);

                frame.Rotated = rotated;
                frame.R1 = r1;
                frame.R2 = r2;
                frame.Flipped = false;
            }
            else
            {
                float textureWidth = texture.Width * (texture.XScale ?? 1f);

                float rx1 = rotated.X - textureWidth / 2;
                float rx2 = rotated.X + textureWidth / 2;
                float ry1 = rotated.Y;
                float ry2 = rotated.Y;

                Vector2 r1 = new(rx1, ry1);
                Vector2 r2 = new(rx2, ry2);

                frame.Rotated = rotated;
                frame.R1 = r1;
                frame.R2 = r2;
            }
        }

        Vector2 RotateVertex(Vector2 p)
        {
            // offset by player coordinates for easier calculations
            // rotate vertex points to face 'up' from player at (0, 0)
            return Geometry2D.RotateVertex(p.X, p.Y, pSin, pCos, px, py);
        }
    }
}
