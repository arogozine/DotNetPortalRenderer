using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public class WallComparerTests
{
    private readonly RenderContext _context = new();

    private SoftwareRendererModels.RenderState.RenderableWall Wall(float x1, float y1, float x2, float y2) =>
        WallTestFactory.Rotate(WallTestFactory.CreateWall(WallTestFactory.CreateSector(), 0, new Vector2(x1, y1), new Vector2(x2, y2)), _context.WallFrames);

    private int Compare(SoftwareRendererModels.RenderState.RenderableWall x, SoftwareRendererModels.RenderState.RenderableWall y) =>
        WallComparer.Compare(x, y, _context.WallFrames);

    [Fact]
    public void Compare_NearerParallelWall_IsInFront()
    {
        var near = Wall(-5, 5, 5, 5);
        var far = Wall(-5, 10, 5, 10);

        Assert.True(Compare(near, far) < 0);
        Assert.True(Compare(far, near) > 0);
    }

    [Fact]
    public void Compare_IsAntisymmetric()
    {
        var a = Wall(-6, 8, -1, 6);
        var b = Wall(1, 12, 7, 9);
        var c = Wall(-3, 4, 4, 5);

        foreach (var (x, y) in new[] { (a, b), (a, c), (b, c) })
        {
            Assert.Equal(Math.Sign(Compare(x, y)), -Math.Sign(Compare(y, x)));
        }
    }

    [Fact]
    public void Compare_WallInFrontOfLineOfOther_UsesSideOfLine()
    {
        // the short wall is on the camera side of the long wall's line even though its centre is further along Y
        var longWall = Wall(-10, 10, 10, 20);
        var shortWall = Wall(-2, 8, 2, 9);

        Assert.True(Compare(shortWall, longWall) < 0);
        Assert.True(Compare(longWall, shortWall) > 0);
    }

    [Fact]
    public void Compare_CollinearWalls_AreUndecided()
    {
        var left = Wall(-10, 10, -2, 10);
        var right = Wall(2, 10, 10, 10);

        Assert.Equal(0, Compare(left, right));
        Assert.Equal(0, Compare(right, left));
    }

    [Fact]
    public void Compare_CrossingWalls_AreUndecided()
    {
        var a = Wall(-5, 5, 5, 15);
        var b = Wall(-5, 15, 5, 5);

        Assert.Equal(0, Compare(a, b));
    }

    [Fact]
    public void Compare_SharedVertexWalls_AreDecided()
    {
        // both meet at (0, 10); the second bends away from the camera
        var first = Wall(-8, 6, 0, 10);
        var second = Wall(0, 10, 8, 20);

        Assert.NotEqual(0, Compare(first, second));
    }

    // AI Assisted: E4L1 sector 389. The door's end wall touches the doorway's line, and rotation noise moved
    // that point off the line at the first position only
    [Theory]
    [InlineData(-1543.4814f, 3467.0815f)]
    [InlineData(-1554.1112f, 3469.9785f)]
    public void Compare_EndpointOnOtherLineAfterRotation_IsStillDecided(float playerX, float playerY)
    {
        (float sin, float cos) = MathF.SinCos(2.8755283f);
        var sector = WallTestFactory.CreateSector();

        WallHelper helper = WallTestFactory.CreateHelper(_context);

        SoftwareRendererModels.RenderState.RenderableWall Rotated(Vector2 a, Vector2 b)
        {
            var wall = WallTestFactory.CreateWall(sector, 0, a, b);
            _context.WallFrames.For(wall).R1 = a;
            _context.WallFrames.For(wall).R2 = b;
            return helper.RotateWall(wall, sin, cos, playerX, playerY);
        }

        var doorway = Rotated(new Vector2(-1868, 3476), new Vector2(-1868, 3588));
        var doorEnd = Rotated(new Vector2(-1868, 3476.25f), new Vector2(-1860, 3476.25f));

        Assert.True(Compare(doorEnd, doorway) < 0);
        Assert.True(Compare(doorway, doorEnd) > 0);
    }

    [Fact]
    public void Compare_SwappedArguments_FlipsTheResultForSeparatedWalls()
    {
        var near = Wall(-5, 5, 5, 5);
        var far = Wall(-5, 10, 5, 10);

        Assert.Equal(-Math.Sign(Compare(near, far)), Math.Sign(Compare(far, near)));
    }
}
