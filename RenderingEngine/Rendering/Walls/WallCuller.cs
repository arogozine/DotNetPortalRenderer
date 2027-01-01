using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;
using Tooling;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>removes the walls that cannot be seen</summary>
internal sealed class WallCuller
{
    private readonly int _width;
    private readonly ColumnRange _strip;
    private readonly bool[] _visibility;
    private readonly WallFrameBuffer _frames;

    public WallCuller(int width, ColumnRange strip, WallFrameBuffer frames)
    {
        _width = width;
        _strip = strip;
        _visibility = new bool[width];
        _frames = frames;
    }

    /// <summary>
    /// In 2.5D Game Engines, walls are culled when both points are behind the player, both points are beside the render cone,
    /// or the wall faces away from the player. See https://theforceengine.github.io/2020/05/16/DFRender1.html
    /// </summary>
    public static bool IsBehindPlayer(MapWall wall, in WallFrame wallFrame)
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

    public Span<MapWall> CullWallsOutsideOfWindow(Span<MapWall> rotatedWalls, NeighborsToRender sectorInfo)
    {
        // if the horizontal window is smaller than [0..width] (ex, a portal far away)
        // we can cull all walls that won't show up to increase performance significantly

        RenderablePortalWall? renderableWall = sectorInfo.RenderableWall;

        // the first sector is seen through the strip
        int xLeft = renderableWall?.XLeft ?? _strip.From;
        int xRight = renderableWall?.XRight ?? _strip.To - 1;

        int j = 0;
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            MapWall wall = rotatedWalls[i];
            ref readonly WallFrame wallFrame = ref _frames.For(wall);

            if (wallFrame.XLeft <= xRight && xLeft <= wallFrame.XRight)
            {
                rotatedWalls[j] = wall;
                j++;
            }
        }

        return rotatedWalls[..j];
    }

    public static Span<MapWall> FilterParentPortalWall(Span<MapWall> rotatedWalls, MapWall parentSectorWall)
    {
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            MapWall wall = rotatedWalls[i];

            if (wall.Id == parentSectorWall.Id)
            {
                rotatedWalls[(i + 1)..].CopyTo(rotatedWalls[i..]);
                return rotatedWalls[..^1];
            }
        }

        return rotatedWalls;
    }

    public Span<MapWall> CullWallsBasedOnVisibility(Span<MapWall> orderedWalls)
    {
        // each wall is visible from XLeft to XRight
        // given a span of sorted walls closest to furthest,
        // we can determine if further away walls can still be rendered

        Span<bool> visibility = _visibility;
        visibility.Fill(true);

        int j = 0;
        for (int i = 0; i < orderedWalls.Length; i++)
        {
            MapWall wall = orderedWalls[i];
            ref readonly WallFrame wallFrame = ref _frames.For(wall);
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
