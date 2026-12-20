using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using static RenderingEngine.SharedHelpers;

namespace RenderingEngine.Rendering.Walls;

/// <summary>AI Assisted: removes the walls that cannot be seen</summary>
internal sealed class WallCuller
{
    private readonly int _width;
    private readonly bool[] _visibility;
    private readonly RenderContext _context;

    public WallCuller(int width, RenderContext context)
    {
        _width = width;
        _visibility = new bool[width];
        _context = context;
    }

    /// <summary>
    /// AI Assisted: In 2.5D Game Engines, walls are culled when both points are behind the player, both points are beside the render cone,
    /// or the wall faces away from the player. See https://theforceengine.github.io/2020/05/16/DFRender1.html
    /// </summary>
    public static bool IsBehindPlayer(RenderableWall wall, in WallFrame wallFrame)
    {
        (float x1, float y1) = wallFrame.R1;
        (float x2, float y2) = wallFrame.R2;

        if (y1 <= 0f && y2 <= 0f)
        {
            return true;
        }

        if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
        {
            return true;
        }

        return !wall.TwoSided && x2 * y1 < y2 * x1;
    }

    public static bool IsInView(in WallFrame wallFrame)
    {
        return wallFrame.IntersectsView && wallFrame.YLeftFloor >= wallFrame.YLeftCeil;
    }

    public Span<RenderableWall> CullWallsOutsideOfWindow(Span<RenderableWall> rotatedWalls, NeighborsToRender sectorInfo)
    {
        // if the horizontal window is smaller than [0..width] (ex, a portal far away)
        // we can cull all walls that won't show up to increase performance significantly

        RenderablePortalWall? renderableWall = sectorInfo.RenderableWall;

        if (renderableWall is null)
        {
            return rotatedWalls;
        }

        int xLeft = renderableWall.XLeft;
        int xRight = renderableWall.XRight;

        int j = 0;
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            RenderableWall wall = rotatedWalls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

            if (WithinInclusive(wallFrame.XLeft, xLeft, xRight) || WithinInclusive(wallFrame.XRight, xLeft, xRight) || WithinInclusive(xLeft, wallFrame.XLeft, wallFrame.XRight) || WithinInclusive(xRight, wallFrame.XLeft, wallFrame.XRight))
            {
                rotatedWalls[j] = wall;
                j++;
            }
        }

        return rotatedWalls[..j];
    }

    public static Span<RenderableWall> FilterParentPortalWall(Span<RenderableWall> rotatedWalls, RenderableWall parentSectorWall)
    {
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            RenderableWall wall = rotatedWalls[i];

            if (wall.Id == parentSectorWall.Id)
            {
                for (int j = i + 1; j < rotatedWalls.Length; j++, i++)
                {
                    rotatedWalls[i] = rotatedWalls[j];
                }

                rotatedWalls = rotatedWalls[..i];
                return rotatedWalls;
            }
        }

        return rotatedWalls;
    }

    public Span<RenderableWall> CullWallsBasedOnVisibility(Span<RenderableWall> orderedWalls)
    {
        // each wall is visible from XLeft to XRight
        // given a span of sorted walls closest to furthest,
        // we can determine if further away walls can still be rendered

        Span<bool> visibility = this._visibility;
        visibility.Fill(true);

        int j = 0;
        for (int i = 0; i < orderedWalls.Length; i++)
        {
            RenderableWall wall = orderedWalls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);
            int xLeft = wallFrame.XLeft;
            int xRight = wallFrame.XRight;

            int xRightExclusive = Math.Min(xRight + 1, _width);
            Span<bool> subspan = visibility[xLeft..xRightExclusive];
            bool visible = subspan.Contains(true);
            
            if (visible)
            {
                subspan.Clear();
                orderedWalls[j] = wall;
                j++;
            }
        }

        return orderedWalls[..j];
    }
}
