using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>moves sprites into camera space, directly or through a mirror</summary>
internal sealed class SpriteTransform
{
    private readonly RenderContext _context;
    private readonly SpriteFrameBuffer _frames;
    private readonly SpriteViewSelector _viewSelector;

    private RenderableSprite[] _rotatedSprites = new RenderableSprite[32];

    public SpriteTransform(RenderContext context)
    {
        _context = context;
        _frames = context.SpriteFrames;
        _viewSelector = new SpriteViewSelector(_frames);
    }

    /// <summary>
    /// a copy of <paramref name="s"/> moved into <paramref name="view"/> and rotated relative to the player.
    /// The copies come from object pools, and their view state from the frame buffer's copy arena.
    /// The frame of <paramref name="s"/> must be up to date, see <see cref="RotateSprites"/>.
    /// </summary>
    public RenderableSprite CreateMirroredCopy(RenderableSprite s, PlayerFrame player, MirrorView view)
    {
        float pSin = player.Sin;
        float pCos = player.Cos;
        float px = player.X;
        float py = player.Y;
        Matrix3x2 transform = view.Transform;

        ref SpriteFrame source = ref _frames.For(s);
        bool flipped = view.Flipped ? !source.ViewFlipped : source.ViewFlipped;
        Vector2 rotated = Rotate(s.Location);

        if (s is RenderableFloorSprite floorSprite)
        {
            RenderableFloorSprite copy = _context.MirroredFloorSprite.GetOrCreate();
            copy.Sprite = s.Sprite;
            copy.CopyPlacementFrom(s);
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
            copy.CopyPlacementFrom(s);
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
        (float textureWidth, _) = source.Texture.GetScaledDimensions();

        basicCopy.Sprite = s.Sprite;
        basicCopy.CopyPlacementFrom(s);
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

    /// <summary>
    /// brings the sprite's frame up to date with the view it shows and with where it is now
    /// </summary>
    public void Refresh(RenderableSprite s, PlayerFrame player)
    {
        _viewSelector.DetermineAngle(s, player);

        ref SpriteFrame frame = ref _frames.For(s);

        if (frame.ViewResized)
        {
            Vector2 halfWidth = new(frame.Length * 0.5f, 0f);
            frame.PointA = s.Location - halfWidth;
            frame.PointB = s.Location + halfWidth;
        }
        else
        {
            frame.PointA = s.PointA;
            frame.PointB = s.PointB;
        }
    }

    public Span<RenderableSprite> RotateSprites(scoped ReadOnlySpan<RenderableSprite> sprites, PlayerFrame player)
    {
        if (_rotatedSprites.Length < sprites.Length)
        {
            Array.Resize(ref _rotatedSprites, sprites.Length);
        }

        Span<RenderableSprite> rotatedSprites = _rotatedSprites.AsSpan(0, sprites.Length);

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
            Refresh(s, player);

            ref SpriteFrame frame = ref _frames.For(s);
            GameTextureInfo texture = frame.Texture;

            // projection changes it, so every frame starts from the view's own
            frame.Flipped = frame.ViewFlipped;

            Vector2 rotated = RotateVertex(s.Location);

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
            }
            else if (s is RenderableWallSprite)
            {
                Vector2 r1 = RotateVertex(frame.PointA);
                Vector2 r2 = RotateVertex(frame.PointB);

                frame.Rotated = rotated;
                frame.R1 = r1;
                frame.R2 = r2;
            }
            else
            {
                (float textureWidth, _) = texture.GetScaledDimensions();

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
