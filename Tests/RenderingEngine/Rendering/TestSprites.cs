using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;

namespace Tests.RenderingEngine.Rendering;

/// <summary>
/// a texture that is never drawn, for tests that only need its size.
/// AI Assisted.
/// </summary>
internal sealed class TestTexture : GameTexture
{
    public TestTexture(string name = "test", int width = 8, int height = 8) : base(name, width, height)
    {
    }
}

/// <summary>
/// The one place where tests create sprites as the renderer takes them. The index is where the sprite's frame is kept.
/// AI Assisted.
/// </summary>
internal static class TestSprites
{
    /// <summary>a texture without offsets, scale or flips, 8 by 8 unless given</summary>
    public static GameTextureInfo Info(GameTexture? texture = null) => new()
    {
        Texture = texture ?? new TestTexture(),
        XOffset = 0,
        YOffset = 0,
        Alpha = 1f,
        XScale = null,
        YScale = null,
        Palette = 0,
        RenderingOptions = TextureRenderingOptions.None
    };

    /// <summary>a sprite made by a loader</summary>
    public static RenderableSprite Parse(SpriteDefinition definition, int index = 0) => GameRenderStateLoader.ParseSprite(definition, index);

    /// <summary>a face sprite, whose ends are <paramref name="halfWidth"/> from its location</summary>
    public static RenderableBasicSprite Basic(Vector2 location, int id = 1, int index = 0, int sector = 0, float halfWidth = 0f,
        GameTextureInfo? texture = null, float facing = 0f, GameSpriteAnimation? animation = null) => (RenderableBasicSprite)Parse(new SpriteDefinition
        {
            Id = id,
            SectorId = sector,
            Location = location,
            PointA = location - new Vector2(halfWidth, 0),
            PointB = location + new Vector2(halfWidth, 0),
            Length = halfWidth * 2,
            Angle = 0f,
            Height = 0f,
            Texture = texture ?? Info(),
            Facing = facing,
            AnimationAngle = animation
        }, index);

    /// <summary>a wall sprite between two points, located in the middle</summary>
    public static RenderableWallSprite Wall(Vector2 a, Vector2 b, int id = 1, int index = 0, int sector = 0,
        GameTextureInfo? texture = null, bool twoSided = false) => (RenderableWallSprite)Parse(new WallSprite
        {
            Id = id,
            SectorId = sector,
            Location = (a + b) / 2f,
            PointA = a,
            PointB = b,
            Length = Vector2.Distance(a, b),
            Angle = 0f,
            Height = 0f,
            Texture = texture ?? Info(),
            TwoSided = twoSided
        }, index);

    /// <summary>a floor sprite with the given corners, located in the middle</summary>
    public static RenderableFloorSprite Floor(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int id = 1, int index = 0, int sector = 0,
        float height = 0f, GameTextureInfo? texture = null, bool oneSided = false, bool visibleFromBelow = false) => (RenderableFloorSprite)Parse(new FloorSprite
        {
            Id = id,
            SectorId = sector,
            Location = (a + b + c + d) / 4f,
            PointA = a,
            PointB = b,
            PointC = c,
            PointD = d,
            Angle = 0f,
            Height = height,
            Texture = texture ?? Info(),
            OneSided = oneSided,
            VisibleFromBelow = visibleFromBelow
        }, index);
}
