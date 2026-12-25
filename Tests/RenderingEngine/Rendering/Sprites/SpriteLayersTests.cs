using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteLayersTests
{
    private readonly SpriteLayers _layers = new();

    private static RenderableBasicSprite Sprite(int id) => new()
    {
        Sprite = new SpriteDefinition { Id = id, Location = default, Angle = 0f, Height = 0f, Texture = null! }
    };

    private int[] Ids(int layer) => [.. _layers[layer].ToArray().Select(static sprite => sprite.Id)];

    [Fact]
    public void Add_RangeOfLayers_AddsToEachLayerFromNearToFar()
    {
        _layers.Clear(4);

        _layers.Add(Sprite(1), 1, 2);

        Assert.Empty(Ids(0));
        Assert.Equal([1], Ids(1));
        Assert.Equal([1], Ids(2));
        Assert.Empty(Ids(3));
    }

    [Fact]
    public void Add_SeveralSprites_KeepsTheOrderTheyWereAdded()
    {
        _layers.Clear(1);

        _layers.Add(Sprite(2), 0, 0);
        _layers.Add(Sprite(1), 0, 0);

        Assert.Equal([2, 1], Ids(0));
    }

    [Fact]
    public void Clear_AfterAFrame_EmptiesTheLayersAndAddsTheMissingOnes()
    {
        _layers.Clear(1);
        _layers.Add(Sprite(1), 0, 0);

        _layers.Clear(3);

        Assert.Empty(Ids(0));
        Assert.Empty(Ids(2));
    }
}
