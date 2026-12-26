using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public class WallBunchOrderingTests
{
    private static int IndexOf(RenderableWall[] ordered, RenderableWall wall) => Array.IndexOf(ordered, wall);

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    public void DetermineWallsToRender_ConnectedChainBetweenNearAndFarWalls_OrdersNearChainFar(int segments)
    {
        RenderableSector sector = WallTestFactory.CreateSector(wallCount: segments + 2);

        var chain = new RenderableWall[segments];
        for (int i = 0; i < segments; i++)
        {
            float xA = -8f + (16f * i / segments);
            float xB = -8f + (16f * (i + 1) / segments);
            chain[i] = WallTestFactory.AddWall(sector, i, new Vector2(xA, 10f), new Vector2(xB, 10f));
        }

        RenderableWall far = WallTestFactory.AddWall(sector, segments, new Vector2(-20f, 20f), new Vector2(20f, 20f));
        RenderableWall near = WallTestFactory.AddWall(sector, segments + 1, new Vector2(-2f, 5f), new Vector2(2f, 5f));

        var entry = new NeighborsToRender();
        entry.Initialize(sector);

        RenderableWall[] ordered = WallTestFactory.CreateHelper(new WallFrameBuffer())
            .DetermineWallsToRender(RenderTestHelpers.FrameOf(PlayerAt(0f, 0f, 0f, sin: 1f, cos: 0f)), sector, [], entry)
            .ToArray();

        int nearIndex = IndexOf(ordered, near);
        int farIndex = IndexOf(ordered, far);

        Assert.True(nearIndex >= 0 && farIndex >= 0, $"near={nearIndex} far={farIndex} count={ordered.Length} ids=[{string.Join(",", ordered.Select(w => w.Id))}]");
        Assert.Equal(0, nearIndex);
        Assert.Equal(ordered.Length - 1, farIndex);

        foreach (RenderableWall wall in chain)
        {
            int index = IndexOf(ordered, wall);

            // segments fully hidden behind the near wall are culled
            Assert.True(index == -1 || (index > nearIndex && index < farIndex));
        }
    }
}
