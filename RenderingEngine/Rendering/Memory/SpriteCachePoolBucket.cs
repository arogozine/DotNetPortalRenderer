namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// the open rows of each column for every portal layer, used to clip sprites and transparent walls
/// </summary>
internal enum SpriteCachePoolBucket
{
    WindowTop,
    WindowBottom
}
