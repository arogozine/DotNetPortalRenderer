using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>the sprites each portal layer draws, in the order they were added</summary>
internal sealed class SpriteLayers
{
    private readonly List<List<RenderableSprite>> _layers = [];

    public ReadOnlySpan<RenderableSprite> this[int layer] => CollectionsMarshal.AsSpan(_layers[layer]);

    public void Clear(int layerCount)
    {
        foreach (List<RenderableSprite> layer in _layers)
        {
            layer.Clear();
        }

        while (_layers.Count < layerCount)
        {
            _layers.Add([]);
        }
    }

    /// <summary>adds a sprite to every layer from <paramref name="near"/> to <paramref name="far"/></summary>
    public void Add(RenderableSprite sprite, int near, int far)
    {
        for (int layer = near; layer <= far; layer++)
        {
            _layers[layer].Add(sprite);
        }
    }
}
