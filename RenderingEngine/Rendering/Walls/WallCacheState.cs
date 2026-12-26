namespace RenderingEngine.Rendering.Walls;

[Flags]
internal enum WallCacheState : byte
{
    None = 0,
    Rotated = 1,
    PlaneCalculated = 2,
}
