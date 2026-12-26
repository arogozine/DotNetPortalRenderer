namespace RenderingEngine.Rendering.Textures;

[Flags]
internal enum XyOpts : byte
{
    None = 0,
    FlipX = 1,
    FlipY = 2,
    SwapXY = 4,
    DoubleSize = 8
}