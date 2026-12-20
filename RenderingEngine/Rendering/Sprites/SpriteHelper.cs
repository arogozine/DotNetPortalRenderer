using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;
using RenderingEngine.Simulation;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Determines which sprites can be seen
/// </summary>
internal sealed class SpriteHelper
{
    private readonly int _width;
    private readonly int _height;

    private const float EdgeOnEpsilon = 1e-3f;
    private const float MinDepth = 1e-6f;

    private readonly AssetStore _assets;
    private readonly RenderContext _context;
    private readonly SpriteFrameBuffer _frames;
    private SpriteDepthKey[] _depthKeys = new SpriteDepthKey[32];

    // AI Assisted
    public SpriteHelper(int width, int height, AssetStore assets, RenderContext context)
    {
        this._width = width;
        this._height = height;
        _assets = assets;
        _context = context;
        _frames = context.SpriteFrames;
    }

    public Span<RenderableSprite> GetSpritesForPlayer(PlayerFrame player, Span<RenderableSprite> sprites,
        RenderableSector[] sectors)
    {
        Span<RenderableSprite> rotatedSprites = RotateSprites(sprites, player);

        return GetSpritesForPlayerShared(player, rotatedSprites, sectors);
    }

    /// <summary>
    /// AI Assisted: copies the sprites that stand in the sectors seen through <paramref name="view"/> and moves the copies into the view
    /// </summary>
    public global::Tooling.ArraySegment<RenderableSprite> GetMirroredSprites(PlayerFrame player, Span<RenderableSprite> sprites,
        RenderableSector[] sectors, MirrorView view, IReadOnlySet<int> viewSectorIds)
    {
        if (viewSectorIds.Count == 0)
        {
            return global::Tooling.ArraySegment<RenderableSprite>.Empty;
        }

        global::Tooling.ArraySegment<RenderableSprite> mirrored = _context.MirroredSpriteArrayPool.Request(sprites.Length);
        Span<RenderableSprite> mirroredSpan = mirrored.AsSpan();

        int count = 0;
        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];

            if (viewSectorIds.Contains(sprite.SectorId))
            {
                mirroredSpan[count++] = CreateMirroredCopy(sprite, player, view);
            }
        }

        Span<RenderableSprite> rotatedSprites = GetSpritesForPlayerShared(player, mirroredSpan[..count], sectors);

        return mirrored.Slice(0, rotatedSprites.Length);
    }

    private Span<RenderableSprite> GetSpritesForPlayerShared(PlayerFrame player, Span<RenderableSprite> rotatedSprites,
        RenderableSector[] sectors)
    {
        rotatedSprites = FilterOutSpritesBehindPlayer(rotatedSprites);
        rotatedSprites = FilterOutSpritesWithoutSector(rotatedSprites);

        float yaw = player.Yaw;
        float pz = player.Z;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            RenderableSector sector = sectors[sprite.SectorId];
            float yCeil = sector.Ceiling - pz + sprite.Height;
            float yFloor = sector.Floor - pz + sprite.Height;

            frame.SortHeight = MathF.Abs(yFloor);

            if (sprite is RenderableFloorSprite floorSprite)
            {
                CalculateFloorPlane(floorSprite, ref frame, ref _frames.Outline(floorSprite), yFloor, yaw);
            }
            else if (sprite is RenderableWallSprite renderableWall)
            {
                CalculateSpritePlane(renderableWall, ref frame, yCeil, yFloor, yaw);
            }
            else if (sprite is RenderableBasicSprite renderableSprite)
            {
                CalculateSpritePlane(renderableSprite, ref frame, yCeil, yFloor, yaw);
            }
        }

        FilterOutNonIntersectingSprites(ref rotatedSprites);
        AssignDistance(rotatedSprites);

        SortByDepth(rotatedSprites);

        return rotatedSprites;
    }

    // AI Assisted: far to near, then by height, read from the frames once per sprite
    private void SortByDepth(Span<RenderableSprite> sprites)
    {
        if (_depthKeys.Length < sprites.Length)
        {
            Array.Resize(ref _depthKeys, sprites.Length);
        }

        Span<SpriteDepthKey> keys = _depthKeys.AsSpan(0, sprites.Length);

        for (int i = 0; i < sprites.Length; i++)
        {
            ref SpriteFrame frame = ref _frames.For(sprites[i]);
            keys[i] = new SpriteDepthKey(frame.Rotated.Y, frame.SortHeight, sprites[i]);
        }

        ArraySortHelper.Sort(keys, SpriteComparer.Instance);

        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i] = keys[i].Sprite;
        }
    }

    private readonly List<RenderableSprite> _sprites = [];

    public List<RenderableSprite> FilterOutSpritesOutsideDepth(
        scoped Span<RenderableSprite> rotatedSprites,
        IReadOnlySet<int> sectors,
        Span<float> maxDepth, Span<float> minDepth)
    {
        _sprites.Clear();

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            
            if (WithinDepth(sprite, maxDepth, minDepth))
            {
                _sprites.Add(sprite);
            }
        }

        return _sprites;


        bool WithinDepth(RenderableSprite sprite, Span<float> maxDepth, Span<float> minDepth)
        {
            ref SpriteFrame frame = ref _frames.For(sprite);
            float distanceMin = frame.DistanceMin;
            float distanceMax = frame.DistanceMax;

            if (!minDepth.IsEmpty)
            {
                for (int x = frame.XLeft; x <= frame.XRight; x++)
                {
                    float minDepthX = minDepth[x];
                    float maxDepthX = maxDepth[x];

                    if (minDepthX >= maxDepthX)
                        continue;

                    if (SharedHelpers.WithinInclusive(distanceMin, minDepthX, maxDepthX) ||
                        SharedHelpers.WithinInclusive(distanceMax, minDepthX, maxDepthX) ||
                        SharedHelpers.WithinInclusive(minDepthX, distanceMin, distanceMax) ||
                        SharedHelpers.WithinInclusive(maxDepthX, distanceMin, distanceMax))
                    {
                        return sectors.Contains(sprite.SectorId);
                    }
                }

                return false;
            }

            for (int x = frame.XLeft; x <= frame.XRight; x++)
            {
                if (maxDepth[x] >= distanceMin || maxDepth[x] >= distanceMax)
                {
                    return sectors.Contains(sprite.SectorId);
                }
            }

            return false;
        }
    }

    public Span<RenderableSprite> FilterOutSpritesBehindPlayer(Span<RenderableSprite> rotatedSprites)
    {
        // in-place sort out sprites and trim the span

        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            (float x1, float y1) = frame.R1;
            (float x2, float y2) = frame.R2;

            // Similar to Walls
            // 1. We cull sprites that are behind the player
            // 2. We cull sprites where all points are outside the view cone
            // 3. We performn backface culling where appropriate

            if (sprite is RenderableFloorSprite floorSprite)
            {
                (float x3, float y3) = frame.R3;
                (float x4, float y4) = frame.R4;

                if (y1 <= 0f && y2 <= 0f && y3 <= 0f && y4 <= 0f)
                {
                    continue;
                }

                if ((x1 < -y1 && x2 < -y2 && x3 < -y3 && x4 < -y4) || (x1 > y1 && x2 > y2 && x3 > y3 && x4 > y4))
                {
                    continue;
                }

            }
            else // Basic or Wall Sprite
            {
                if (y1 <= 0f && y2 <= 0f)
                {
                    continue;
                }

                if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
                {
                    continue;
                }

                if ((sprite is RenderableWallSprite wallSprite) && wallSprite.TwoSided == false &&
                    (frame.Flipped ? (x2 * y1 < y2 * x1) : (x2 * y1 > y2 * x1)))
                {
                    continue;
                }

            }

            rotatedSprites[j] = sprite;
            j++;
        }

        return rotatedSprites[..j];
    }

    public static Span<RenderableSprite> FilterOutSpritesWithoutSector(Span<RenderableSprite> rotatedSprites)
    {
        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];

            if (sprite.SectorId == -1)
            {
                continue;
            }

            rotatedSprites[j] = sprite;
            j++;
        }

        return rotatedSprites[..j];
    }

    public void FilterOutNonIntersectingSprites(ref Span<RenderableSprite> rotatedSprites)
    {
        // in-place sort out sprites and trim the span

        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            if (!IntersectsView(in frame))
            {
                continue;
            }

            if (sprite is RenderableWallSprite or RenderableBasicSprite)
            {
                if (frame.YLeftCeil == frame.YLeftFloor || frame.YRightCeil == frame.YRightFloor)
                {
                    continue;
                }

                if (frame.YLeftFloor < 0 && frame.YRightFloor < 0)
                {
                    continue;
                }

                if (frame.YLeftCeil > this._height && frame.YRightCeil > this._height)
                {
                    continue;
                }
            }

            rotatedSprites[j] = sprite;
            j++;
        }

        rotatedSprites = rotatedSprites[..j];

        return;

        bool IntersectsView(in SpriteFrame frame)
        {
            if (!frame.IntersectsView)
            {
                return false;
            }

            return ((0 <= frame.XLeft) && (frame.XLeft <= this._width)) || ((0 <= frame.XRight) && (frame.XRight <= this._width));
        }
    }

    // AI Assisted: sprites outside every sector get -1
    public static void AssignSectors(scoped ReadOnlySpan<RenderableSprite> sprites, scoped ReadOnlySpan<RenderableSector> sectors)
    {
        for (int j = 0; j < sprites.Length; j++)
        {
            RenderableSprite sprite = sprites[j];
            sprite.SectorId = SectorLocator.FindInnermost(sectors, sprite.Location) ?? -1;
        }
    }

    private void AssignDistance(scoped ReadOnlySpan<RenderableSprite> sprites)
    {
        int width = this._width;
        float cameraWidthIncr = 2.0f / width;

        for (int j = 0; j < sprites.Length; j++)
        {
            RenderableSprite sprite = sprites[j];
            ref SpriteFrame frame = ref _frames.For(sprite);

            if (sprite is RenderableBasicSprite basicSprite)
            {
                frame.DistanceMin = CalculateDistance(in frame);
                frame.DistanceMax = frame.DistanceMin;
            }
            else if (sprite is RenderableWallSprite wallSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForWallSprite(in frame);
            }
            else if (sprite is RenderableFloorSprite floorSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForFloorSprite(in _frames.Outline(floorSprite));
            }
        }

        return;

        float CalculateDistance(in SpriteFrame frame)
        {
            (float textureWidth, _) = frame.Texture.GetScaledDimensions();

            float ry = frame.Rotated.Y;

            float d2x = textureWidth;
            float t1 = -ry * d2x;

            return t1 / -textureWidth;
        }

        (float DistanceMin, float DistanceMax) CalculateDistanceForWallSprite(in SpriteFrame frame)
        {
            float fromToYDistA = CalculateDistance2(frame.R1, frame.R2, frame.XLeft);
            float fromToYDistB = CalculateDistance2(frame.R1, frame.R2, frame.XRight);

            float distanceMin = MathF.Min(fromToYDistA, fromToYDistB);
            float distanceMax = MathF.Max(fromToYDistA, fromToYDistB);

            return (distanceMin, distanceMax);
        }

        static (float DistanceMin, float DistanceMax) CalculateDistanceForFloorSprite(in FloorOutline outline)
        {
            float distanceMin = float.MaxValue;
            float distanceMax = float.MinValue;

            for (int i = 0; i < outline.PointCount; i++)
            {
                float depth = outline.ClippedPoints[i].Y;
                distanceMin = MathF.Min(distanceMin, depth);
                distanceMax = MathF.Max(distanceMax, depth);
            }

            return (distanceMin, distanceMax);
        }

        float CalculateDistance2(Vector2 r1, Vector2 r2, int x)
        {
            float rx1 = r1.X;
            float ry1 = r1.Y;
            float d2x = r2.X - rx1;
            float d2y = r2.Y - ry1;
            float t1 = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x);

            float cameraRay = -EngineConstants.CameraPlaneX;
            cameraRay += cameraWidthIncr * x;

            return t1 / MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        }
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

        DetermineAngle(s, player);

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

            DetermineAngle(s, player);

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

    // AI Assisted
    private void DetermineAngle(RenderableSprite s, PlayerFrame player)
    {
        SpriteDefinition sprite = s.Sprite;

        if (sprite.AnimationAngle is not { AnimationToAngleToTexture.Length: > 0 } animation)
        {
            return;
        }

        (float mx, float my) = s.Location;
        float dx = player.X - mx;
        float dy = player.Y - my;

        ref SpriteFrame frame = ref _frames.For(s);

        // the view is chosen by where the player stands relative to where the sprite faces
        frame.AngleToPlayer = MathFormulas.ClampAngle(MathF.Atan2(dy, dx) - sprite.Facing);

        TextureAngle[][] frames = animation.AnimationToAngleToTexture;
        TextureAngle selectedAngle = SelectView(frames[SelectFrame(frames.Length, animation.FrameSeconds, player.AnimationSeconds)], frame.AngleToPlayer);

        // two views can share a tile and differ only by the mirroring
        frame.Flipped = selectedAngle.Flipped;

        if (frame.Texture.Texture != selectedAngle.Texture)
        {
            // AI Assisted: the copy belongs to this view, the shared sprite is not changed
            frame.Texture = sprite.Texture.Copy(selectedAngle.Texture);

            (float width, _) = frame.Texture.GetScaledDimensions();

            (float x, float y) = sprite.Location;

            float rx1 = x - width * 0.5f;
            float rx2 = x + width * 0.5f;
            float ry1 = y;
            float ry2 = y;

            frame.Length = width;
            frame.PointA = new Vector2(rx1, ry1);
            frame.PointB = new Vector2(rx2, ry2);
        }
    }

    /// <summary>AI Assisted: the animation frame shown <paramref name="seconds"/> into the animation.</summary>
    internal static int SelectFrame(int frameCount, float frameSeconds, float seconds)
    {
        if (frameCount <= 1 || frameSeconds <= 0f)
        {
            return 0;
        }

        return float.ConvertToIntegerNative<int>(seconds / frameSeconds) % frameCount;
    }

    /// <summary>AI Assisted: the view whose angle is closest to <paramref name="angle"/>, measuring across the 0 / 2π seam.</summary>
    internal static TextureAngle SelectView(ReadOnlySpan<TextureAngle> views, float angle)
    {
        const float twoPi = 2 * MathF.PI;

        TextureAngle selected = views[0];
        float closest = float.MaxValue;

        for (int i = 0; i < views.Length; i++)
        {
            float distance = MathF.Abs(angle - views[i].Angle);
            distance = distance > MathF.PI ? twoPi - distance : distance;

            if (distance < closest)
            {
                closest = distance;
                selected = views[i];
            }
        }

        return selected;
    }

    #region Calculate Plane

    public void CalculateSpritePlane(RenderableBasicSprite sprite, ref SpriteFrame frame, float yCeil, float yFloor, float yaw)
    {
        GameTextureInfo textureInfo = frame.Texture;
        GameTexture texture = _assets.GetTexture(textureInfo);
        float textureHeight = texture.Height * (textureInfo.YScale ?? 1f);

        (float rx1, float ry1) = frame.R1;
        (float rx2, float ry2) = frame.R2;

        float yLeftCeil, yLeftFloor, yRightCeil, yRightFloor;
        float scale = _width * -EngineConstants.HeightToWidthRatio;
        float halfWidth = _width / 2f;
        float halfHeight = _height / 2f;

        float xLeft = halfWidth - rx1 / ry1 * scale;
        float xRight = halfWidth - rx2 / ry2 * scale;

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            // frame.Flipped = true;
        }

        // part of the wall is in the back
        if (ry1 <= 0f || ry2 <= 0f)
        {
            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            bool intersectsL = SlopeMath.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = SlopeMath.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;

                xLeft = 0;
                xRight = _width - 1;

                frame.IntersectsView = true;
                frame.Flipped = !frame.Flipped;
            }
            else if (intersectsL || intersectsR)
            {
                float xDistance = intersectsL ? xDistanceL : xDistanceR;
                float yDistance = intersectsL ? yDistanceL : yDistanceR;

                if (ry1 <= 0f)
                {
                    rx1 = xDistance;
                    ry1 = yDistance;
                    xLeft = halfWidth - rx1 / ry1 * scale;
                }
                else
                {
                    rx2 = xDistance;
                    ry2 = yDistance;
                    xRight = halfWidth - rx2 / ry2 * scale;
                }

                frame.Flipped = !frame.Flipped;
            }
            else
            {
                // despite one the wall going behind the player's view
                // player's view doesn't intersect at corners
                // we assume wall can't be drawn
                frame.IntersectsView = false;
                return;
            }
        }

        if (xLeft == xRight)
        {
            frame.IntersectsView = false;
            return;
        }

        Clamp(ref xLeft, ref xRight);

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            frame.Flipped = !frame.Flipped;
        }

        frame.IntersectsView |= WallProjection.CalculatePlaneIntersectionsForWall(_width, xLeft, xRight, ref rx1, ref ry1, ref rx2, ref ry2);

        if (frame.IntersectsView)
        {
            yCeil = yFloor + textureHeight;
            yLeftCeil = halfHeight - (yCeil / ry1 - yaw) * _height;
            yLeftFloor = halfHeight - (yFloor / ry1 - yaw) * _height;
            yRightCeil = halfHeight - (yCeil / ry2 - yaw) * _height;
            yRightFloor = halfHeight - (yFloor / ry2 - yaw) * _height;

            // sprite.C1 = new(rx1, ry1);
            // sprite.C2 = new(rx2, ry2);

            frame.XLeft = float.ConvertToIntegerNative<int>(xLeft);
            frame.XRight = float.ConvertToIntegerNative<int>(xRight);
            frame.YLeftCeil = float.ConvertToIntegerNative<int>(yLeftCeil);
            frame.YLeftFloor = float.ConvertToIntegerNative<int>(yLeftFloor);
            frame.YRightCeil = float.ConvertToIntegerNative<int>(yRightCeil);
            frame.YRightFloor = float.ConvertToIntegerNative<int>(yRightFloor);
        }

        return;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Clamp(ref float xLeft, ref float xRight)
        {
            xLeft = Math.Clamp(xLeft, 0f, _width - 1f);
            xRight = Math.Clamp(xRight, 0f, _width - 1f);
        }
    }

    public void CalculateSpritePlane(RenderableWallSprite sprite, ref SpriteFrame frame, float yCeil, float yFloor, float yaw)
    {
        GameTextureInfo textureInfo = frame.Texture;
        GameTexture texture = _assets.GetTexture(textureInfo);
        float textureHeight = texture.Height * (textureInfo.YScale ?? 1f);

        (float rx1, float ry1) = frame.R1;
        (float rx2, float ry2) = frame.R2;

        float yLeftCeil, yLeftFloor, yRightCeil, yRightFloor;
        float scale = _width * -EngineConstants.HeightToWidthRatio;
        float halfWidth = _width / 2f;
        float halfHeight = _height / 2f;

        float xLeft = halfWidth - rx1 / ry1 * scale;
        float xRight = halfWidth - rx2 / ry2 * scale;

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            frame.Flipped = true;
        }

        // part of the wall is in the back
        if (ry1 <= 0f || ry2 <= 0f)
        {
            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            bool intersectsL = SlopeMath.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = SlopeMath.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;

                xLeft = 0;
                xRight = _width - 1;

                frame.IntersectsView = true;
                //frame.Flipped = true;
            }
            else if (intersectsL || intersectsR)
            {
                float xDistance = intersectsL ? xDistanceL : xDistanceR;
                float yDistance = intersectsL ? yDistanceL : yDistanceR;

                if (ry1 <= 0f)
                {
                    rx1 = xDistance;
                    ry1 = yDistance;
                    xLeft = halfWidth - rx1 / ry1 * scale;
                }
                else
                {
                    rx2 = xDistance;
                    ry2 = yDistance;
                    xRight = halfWidth - rx2 / ry2 * scale;
                }

                //frame.Flipped = true;
            }
            else
            {
                // despite one the wall going behind the player's view
                // player's view doesn't intersect at corners
                // we assume wall can't be drawn
                frame.IntersectsView = false;
                return;
            }
        }

        if (xLeft == xRight)
        {
            frame.IntersectsView = false;
            return;
        }

        Clamp(ref xLeft, ref xRight);

        {
            frame.Flipped = frame.Flipped ? rx2 * ry1 < ry2 * rx1 : rx2 * ry1 > ry2 * rx1;
        }

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            //frame.Flipped = !frame.Flipped;
        }

        frame.IntersectsView |= WallProjection.CalculatePlaneIntersectionsForWall(_width, xLeft, xRight, ref rx1, ref ry1, ref rx2, ref ry2);

        if (frame.IntersectsView)
        {
            yCeil = yFloor + textureHeight;
            yLeftCeil = halfHeight - (yCeil / ry1 - yaw) * _height;
            yLeftFloor = halfHeight - (yFloor / ry1 - yaw) * _height;
            yRightCeil = halfHeight - (yCeil / ry2 - yaw) * _height;
            yRightFloor = halfHeight - (yFloor / ry2 - yaw) * _height;

            // sprite.C1 = new(rx1, ry1);
            // sprite.C2 = new(rx2, ry2);

            frame.XLeft = float.ConvertToIntegerNative<int>(xLeft);
            frame.XRight = float.ConvertToIntegerNative<int>(xRight);
            frame.YLeftCeil = float.ConvertToIntegerNative<int>(yLeftCeil);
            frame.YLeftFloor = float.ConvertToIntegerNative<int>(yLeftFloor);
            frame.YRightCeil = float.ConvertToIntegerNative<int>(yRightCeil);
            frame.YRightFloor = float.ConvertToIntegerNative<int>(yRightFloor);
        }

        return;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Clamp(ref float xLeft, ref float xRight)
        {
            xLeft = Math.Clamp(xLeft, 0f, _width - 1f);
            xRight = Math.Clamp(xRight, 0f, _width - 1f);
        }
    }

    // AI Assisted: clips the floor quad to the view frustum in camera space, then projects the clipped polygon.
    public void CalculateFloorPlane(RenderableFloorSprite sprite, ref SpriteFrame frame, ref FloorOutline outline, float yFloor, float yaw)
    {
        frame.IntersectsView = false;
        outline.PointCount = 0;

        if (MathF.Abs(yFloor) < EdgeOnEpsilon)
        {
            return;
        }

        // yFloor > 0: the sprite is above the eye, so only its underside can be seen
        if (sprite.OneSided && (yFloor > 0f) != sprite.VisibleFromBelow)
        {
            return;
        }

        Span<Vector2> source = stackalloc Vector2[FloorOutline.MaxPoints];
        Span<Vector2> target = stackalloc Vector2[FloorOutline.MaxPoints];

        // ring order of the rectangle: A, B, D, C
        source[0] = frame.R1;
        source[1] = frame.R2;
        source[2] = frame.R4;
        source[3] = frame.R3;

        int count = 4;

        // planes are (a * x + b * depth + c >= 0): left, right, top of the screen, bottom of the screen
        count = ClipPolygon(source, count, target, 1f, 1f, 0f);
        count = ClipPolygon(target, count, source, -1f, 1f, 0f);
        count = ClipPolygon(source, count, target, 0f, 0.5f + yaw, -yFloor);
        count = ClipPolygon(target, count, source, 0f, 0.5f - yaw, yFloor);

        if (count < 3)
        {
            return;
        }

        float scale = _width * -EngineConstants.HeightToWidthRatio;
        float halfWidth = _width / 2f;
        float halfHeight = _height / 2f;
        float maxX = _width - 1f;
        float maxY = _height - 1f;

        float minScreenX = float.MaxValue;
        float maxScreenX = float.MinValue;

        for (int i = 0; i < count; i++)
        {
            Vector2 p = source[i];
            float depth = MathF.Max(p.Y, MinDepth);

            float screenX = Math.Clamp(halfWidth - p.X / depth * scale, 0f, maxX);
            float screenY = Math.Clamp(halfHeight - (yFloor / depth - yaw) * _height, 0f, maxY);

            outline.ClippedPoints[i] = p;
            outline.ScreenPoints[i] = new Vector2(screenX, screenY);

            minScreenX = MathF.Min(minScreenX, screenX);
            maxScreenX = MathF.Max(maxScreenX, screenX);
        }

        int xLeft = float.ConvertToIntegerNative<int>(MathF.Ceiling(minScreenX));
        int xRight = float.ConvertToIntegerNative<int>(MathF.Floor(maxScreenX));

        // narrower than a column
        if (xLeft > xRight)
        {
            return;
        }

        outline.PointCount = count;
        frame.XLeft = xLeft;
        frame.XRight = xRight;
        frame.IntersectsView = true;

        return;

        static int ClipPolygon(ReadOnlySpan<Vector2> from, int fromCount, Span<Vector2> to, float a, float b, float c)
        {
            if (fromCount < 3)
            {
                return 0;
            }

            int n = 0;
            Vector2 previous = from[fromCount - 1];
            float previousSide = a * previous.X + b * previous.Y + c;

            for (int i = 0; i < fromCount; i++)
            {
                Vector2 current = from[i];
                float currentSide = a * current.X + b * current.Y + c;

                if ((previousSide >= 0f) != (currentSide >= 0f))
                {
                    to[n++] = Vector2.Lerp(previous, current, previousSide / (previousSide - currentSide));
                }

                if (currentSide >= 0f)
                {
                    to[n++] = current;
                }

                previous = current;
                previousSide = currentSide;
            }

            return n;
        }
    }

    #endregion
}
