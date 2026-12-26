using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// the part of a transparent wall seen through one portal, kept to be drawn after the walls behind it
/// </summary>
internal readonly struct TransparentWall
{
    public readonly RenderableWall Wall;
    public readonly int Depth;
    public readonly int XLeft;
    public readonly int XRight;
    public readonly int Offset;  // columns of the wall left of XLeft

    public TransparentWall(RenderableWall wall, int depth, int xLeft, int xRight, int offset)
    {
        Wall = wall;
        Depth = depth;
        XLeft = xLeft;
        XRight = xRight;
        Offset = offset;
    }
}
