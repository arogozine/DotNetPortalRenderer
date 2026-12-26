using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Sprites;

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
/// a sprite as the renderer takes it, and the index of its state, where its frame is kept as well.
/// AI Assisted.
/// </summary>
internal readonly record struct TestSprite(SpriteState State, int Index)
{
    public SpriteInstance Instance => new(Index, Index);

    public static implicit operator SpriteState(TestSprite sprite) => sprite.State;

    public static implicit operator SpriteInstance(TestSprite sprite) => sprite.Instance;
}

/// <summary>
/// The one place where tests create sprites as the renderer takes them.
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

    public static SpriteInstance Place(this SpriteTransform transform, TestSprite sprite, in SpriteCamera camera) =>
        transform.Place(sprite.Index, sprite.State, in camera);

    /// <summary>a face sprite, whose ends are <paramref name="halfWidth"/> from its location</summary>
    public static TestSprite Basic(Vector2 location, int id = 1, int index = 0, int sector = 0, float halfWidth = 0f,
        GameTextureInfo? texture = null, float facing = 0f, GameSpriteAnimation? animation = null) => Create(new MapSprite
        {
            Id = id,
            Origin = location,
            PointA = location - new Vector2(halfWidth, 0),
            PointB = location + new Vector2(halfWidth, 0),
            Length = halfWidth * 2,
            Angle = 0f,
            Texture = texture ?? Info(),
            Facing = facing,
            AnimationAngle = animation
        }, index, sector);

    /// <summary>a wall sprite between two points, located in the middle</summary>
    public static TestSprite Wall(Vector2 a, Vector2 b, int id = 1, int index = 0, int sector = 0,
        GameTextureInfo? texture = null, bool twoSided = false) => Create(new MapWallSprite
        {
            Id = id,
            Origin = (a + b) / 2f,
            PointA = a,
            PointB = b,
            Length = Vector2.Distance(a, b),
            Angle = 0f,
            Texture = texture ?? Info(),
            TwoSided = twoSided
        }, index, sector);

    /// <summary>a floor sprite with the given corners, located in the middle</summary>
    public static TestSprite Floor(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int id = 1, int index = 0, int sector = 0,
        float height = 0f, GameTextureInfo? texture = null, bool oneSided = false, bool visibleFromBelow = false) => Create(new MapFloorSprite
        {
            Id = id,
            Origin = (a + b + c + d) / 4f,
            PointA = a,
            PointB = b,
            PointC = c,
            PointD = d,
            Angle = 0f,
            Texture = texture ?? Info(),
            OneSided = oneSided,
            VisibleFromBelow = visibleFromBelow
        }, index, sector, height);

    private static TestSprite Create(MapSprite sprite, int index, int sector, float height = 0f) =>
        new(new SpriteState(sprite, sprite.Origin, sector, height, Visible: true), index);
}
