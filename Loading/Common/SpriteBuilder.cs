using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Tooling;

namespace Loading.Common;

// AI Assisted
// mutable while a map loads. Build() computes the sprite's screen geometry from its texture,
// so the read-only MapSprite is complete when it is created, and returns the state the sprite starts with.
internal class SpriteBuilder
{
    public required int Id { get; set; }
    public int SectorId { get; set; }
    public required Vector2 Location { get; set; }
    public required float Angle { get; set; }
    public required float Height { get; set; }
    public required TextureInfoBuilder Texture { get; set; }
    public GameSpriteAnimation? AnimationAngle { get; set; }
    public float Facing { get; set; }
    public short? Shade { get; set; }

    public virtual SpriteState Build()
    {
        GameTextureInfo texture = Texture.Build();
        (float width, _) = texture.GetScaledDimensions();
        (float x, float y) = Location;

        float rx1 = x - width * 0.5f;
        float rx2 = x + width * 0.5f;

        return CreateState(new MapSprite
        {
            Id = Id,
            Origin = Location,
            PointA = new Vector2(rx1, y),
            PointB = new Vector2(rx2, y),
            Angle = Angle,
            Texture = texture,
            AnimationAngle = AnimationAngle,
            Facing = Facing,
            Length = width,
            Shade = Shade
        }, Height);
    }

    protected SpriteState CreateState(MapSprite sprite, float height) => new(
        Sprite: sprite,
        Location: Location,
        SectorId: SectorId,
        Height: height,
        Visible: true);
}

internal sealed class WallSpriteBuilder : SpriteBuilder
{
    public bool TwoSided { get; set; }

    public override SpriteState Build()
    {
        GameTextureInfo texture = Texture.Build();
        (float width, _) = texture.GetScaledDimensions();
        (float x, float y) = Location;

        float rx1 = x - width * 0.5f;
        float rx2 = x + width * 0.5f;
        float ry1 = y;
        float ry2 = y;

        (float sin, float cos) = MathF.SinCos(Angle);
        (float xOffset, float yOffset) = texture.GetSpriteOffsets();

        if (texture.RenderingOptions.IsFlippedX)
        {
            xOffset = -xOffset;
        }

        if (texture.RenderingOptions.IsFlippedY)
        {
            yOffset = -yOffset;
        }

        (rx1, ry1) = Geometry2D.RotateVertex(rx1, ry1, sin, cos, x, y);
        (rx2, ry2) = Geometry2D.RotateVertex(rx2, ry2, sin, cos, x, y);

        // the ends move along the sprite, the position stays
        Vector2 shift = new Vector2(sin, cos) * xOffset;

        rx1 += x + shift.X;
        ry1 += y + shift.Y;
        rx2 += x + shift.X;
        ry2 += y + shift.Y;

        return CreateState(new MapWallSprite
        {
            Id = Id,
            Origin = Location,
            PointA = new Vector2(rx1, ry1),
            PointB = new Vector2(rx2, ry2),
            Angle = Angle,
            Texture = texture,
            AnimationAngle = AnimationAngle,
            Facing = Facing,
            Length = width,
            Shade = Shade,
            TwoSided = TwoSided
        }, Height + yOffset);
    }
}

internal sealed class FloorSpriteBuilder : SpriteBuilder
{
    public bool OneSided { get; set; }
    public bool VisibleFromBelow { get; set; }

    public override SpriteState Build()
    {
        GameTextureInfo texture = Texture.Build();
        (float width, float height) = texture.GetScaledDimensions();
        (float x, float y) = Location;
        (float sin, float cos) = MathF.SinCos(Angle);

        float xFrom = x - width * 0.5f;
        float xTo = x + width * 0.5f;
        float yTo = y - height * 0.5f;
        float yFrom = y + height * 0.5f;

        (float xOffset, float yOffset) = texture.GetSpriteOffsets();

        if (texture.RenderingOptions.IsFlippedX)
        {
            xOffset = -xOffset;
        }

        // flip Y does not mirror a floor sprite, it only negates this offset
        if (texture.RenderingOptions.IsFlippedY)
        {
            yOffset = -yOffset;
        }

        // against the tile's right (sin, cos) and down (cos, -sin) directions
        Vector2 shift = new(-(sin * xOffset) - (cos * yOffset), (sin * yOffset) - (cos * xOffset));

        return CreateState(new MapFloorSprite
        {
            Id = Id,
            Origin = Location,
            PointA = Geometry2D.RotateVertexAroundPoint(xFrom, yFrom, sin, cos, x, y) + shift,
            PointB = Geometry2D.RotateVertexAroundPoint(xTo, yFrom, sin, cos, x, y) + shift,
            PointC = Geometry2D.RotateVertexAroundPoint(xFrom, yTo, sin, cos, x, y) + shift,
            PointD = Geometry2D.RotateVertexAroundPoint(xTo, yTo, sin, cos, x, y) + shift,
            Angle = Angle,
            Texture = texture,
            AnimationAngle = AnimationAngle,
            Facing = Facing,
            Shade = Shade,
            OneSided = OneSided,
            VisibleFromBelow = VisibleFromBelow
        }, Height);
    }
}
