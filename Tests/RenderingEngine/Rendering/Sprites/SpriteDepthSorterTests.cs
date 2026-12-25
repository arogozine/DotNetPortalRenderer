using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// camera space: x across, y is the depth. Heights are relative to the eye.
public class SpriteDepthSorterTests
{
    private readonly SpriteDepthSorter _sorter = new(new SpriteFrameBuffer());

    private static SpriteOrderKey Upright(int id, Vector2 a, Vector2 b, float bottom = -40f, float top = 10f) => new()
    {
        Sprite = Sprite(id),
        Id = id,
        Depth = (a.Y + b.Y) / 2f,
        Bottom = bottom,
        Top = top,
        A = a,
        B = b,
        XLeft = 0,
        XRight = 100
    };

    private static SpriteOrderKey Facing(int id, float x, float depth, float bottom = -40f, float top = 10f) =>
        Upright(id, new Vector2(x - 8f, depth), new Vector2(x + 8f, depth), bottom, top);

    private static SpriteOrderKey Flat(int id, float depth, float height) => new()
    {
        Sprite = Sprite(id),
        Id = id,
        IsFlat = true,
        Depth = depth,
        Bottom = height,
        Top = height,
        XLeft = 0,
        XRight = 100
    };

    private static RenderableBasicSprite Sprite(int id) => new()
    {
        Sprite = new SpriteDefinition { Id = id, Location = default, Angle = 0f, Height = 0f, Texture = null! }
    };

    private int[] Order(params SpriteOrderKey[] keys)
    {
        var sprites = new RenderableSprite[keys.Length];
        _sorter.Order(keys, sprites);
        return [.. sprites.Select(s => s.Id)];
    }

    [Fact]
    public void Order_FacingSprites_AreDrawnFarToNear()
    {
        Assert.Equal([2, 3, 1], Order(Facing(1, 0, 50), Facing(2, 0, 200), Facing(3, 0, 100)));
    }

    [Fact]
    public void Order_SpriteStandingBehindTheCentreOfAFloorSprite_IsDrawnAfterIt()
    {
        Assert.Equal([1, 2], Order(Flat(1, 100, -40f), Facing(2, 0, 120)));
    }

    [Fact]
    public void Order_SpriteBelowARaisedFloorSprite_IsDrawnBeforeIt()
    {
        // the floor sprite is below the eye, and the other sprite is below the floor sprite
        Assert.Equal([2, 1], Order(Flat(1, 100, -10f), Facing(2, 0, 80, -60f, -20f)));
    }

    [Fact]
    public void Order_SpriteHangingUnderAFloorSpriteAboveTheEye_IsDrawnAfterIt()
    {
        Assert.Equal([1, 2], Order(Flat(1, 100, 40f), Facing(2, 0, 120, 0f, 30f)));
    }

    [Fact]
    public void Order_FloorSpritesBelowTheEye_LowerOneIsDrawnFirst()
    {
        Assert.Equal([1, 2], Order(Flat(1, 50, -40f), Flat(2, 100, -20f)));
    }

    [Theory]
    // in front of the slanted line, though farther than its centre
    [InlineData(30f, 110f, new[] { 1, 2 })]
    // behind the slanted line, though nearer than its centre
    [InlineData(-30f, 90f, new[] { 2, 1 })]
    public void Order_SpriteBesideASlantedWallSprite_FollowsTheSideOfItsLine(float x, float depth, int[] expected)
    {
        SpriteOrderKey wall = Upright(1, new Vector2(-50, 60), new Vector2(50, 140));

        Assert.Equal(expected, Order(wall, Facing(2, x, depth)));
    }

    [Fact]
    public void Order_SpritesThatShareNoColumns_KeepTheDepthOrder()
    {
        SpriteOrderKey floor = Flat(1, 100, -40f) with { XRight = 10 };
        SpriteOrderKey standing = Facing(2, 0, 120) with { XLeft = 20 };

        Assert.Equal([2, 1], Order(floor, standing));
    }

    [Theory]
    // the wall sprite's plane puts the other behind it, which only counts when a layer draws both
    [InlineData(0, 0, 1, 1, new[] { 1, 2 })]
    [InlineData(1, 1, 0, 0, new[] { 1, 2 })]
    [InlineData(0, 1, 1, 2, new[] { 2, 1 })]
    public void Order_SpritesBesideASlantedWallSprite_AreConstrainedOnlyWhenTheyShareALayer(
        int wallNear, int wallFar, int near, int far, int[] expected)
    {
        SpriteOrderKey wall = Upright(1, new Vector2(-50, 60), new Vector2(50, 140)) with { NearLayer = wallNear, FarLayer = wallFar };
        SpriteOrderKey standing = Facing(2, -30, 90) with { NearLayer = near, FarLayer = far };

        Assert.Equal(expected, Order(wall, standing));
    }

    [Fact]
    public void Order_EqualDepthAndHeight_DoesNotDependOnTheInputOrder()
    {
        Assert.Equal([1, 2, 3], Order(Facing(3, 0, 50), Facing(1, 0, 50), Facing(2, 0, 50)));
        Assert.Equal([1, 2, 3], Order(Facing(2, 0, 50), Facing(3, 0, 50), Facing(1, 0, 50)));
    }

    [Fact]
    public void Order_SpritesThatCoverEachOtherInACycle_BreaksTheCycleAtTheFarthest()
    {
        SpriteOrderKey far = Upright(3, new Vector2(0, 100), new Vector2(-30, 190));
        SpriteOrderKey middle = Upright(2, new Vector2(30, 80), new Vector2(50, 130));
        SpriteOrderKey near = Upright(1, new Vector2(-10, 40), new Vector2(-60, 150));

        Assert.Equal(1, SpriteOcclusion.Order(far, middle));
        Assert.Equal(1, SpriteOcclusion.Order(middle, near));
        Assert.Equal(-1, SpriteOcclusion.Order(far, near));

        Assert.Equal([3, 1, 2], Order(far, middle, near));
    }

    // sprite 1 waits for sprite 3, and must still be drawn before sprite 2, which shares its columns
    [Fact]
    public void Order_FartherSpriteWaitingForAThird_IsStillDrawnBeforeANearerOverlappingOne()
    {
        SpriteOrderKey floor = Flat(1, 100, -40f);
        SpriteOrderKey through = Facing(2, -12, 80, -60f, 0f) with { XRight = 40 };
        SpriteOrderKey under = Facing(3, 12, 60, -80f, -50f) with { XLeft = 60 };

        Assert.Equal(0, SpriteOcclusion.Order(floor, through));
        Assert.Equal([3, 1, 2], Order(floor, through, under));
    }

    [Theory]
    // on one line
    [InlineData(100f)]
    // crossing
    [InlineData(80f)]
    public void Order_UprightSpritesWithoutAGeometricOrder_KeepTheDepthOrderWhileAThirdReorders(float nearerEnd)
    {
        SpriteOrderKey wall = Upright(1, new Vector2(-20, 100), new Vector2(20, 100)) with { Depth = 101 };
        SpriteOrderKey other = Upright(2, new Vector2(-10, 200 - nearerEnd), new Vector2(10, nearerEnd));
        other = other with { Depth = 99, XRight = 40 };
        // wholly behind the line of the wall, though its sorting depth is the nearest
        SpriteOrderKey behind = Facing(3, 12, 110) with { Depth = 50, XLeft = 60 };

        Assert.Equal(0, SpriteOcclusion.Order(wall, other));
        Assert.Equal([3, 1, 2], Order(wall, other, behind));
    }

    [Fact]
    public void Order_FloorSpritesInOnePlane_KeepTheDepthOrderWhileAThirdReorders()
    {
        SpriteOrderKey farther = Flat(1, 100, -40f);
        SpriteOrderKey nearer = Flat(2, 90, -40f) with { XRight = 40 };
        SpriteOrderKey under = Facing(3, 0, 60, -80f, -50f) with { XLeft = 60 };

        Assert.Equal([3, 1, 2], Order(farther, nearer, under));
    }

    [Fact]
    public void Order_DepthOrderThatContradictsThePlanes_YieldsToThePlanes()
    {
        SpriteOrderKey floor = Flat(1, 200, -40f);
        SpriteOrderKey through = Facing(2, 0, 100, -60f, 0f);
        SpriteOrderKey under = Facing(3, 0, 60, -80f, -50f);

        Assert.Equal([2, 3, 1], Order(floor, through, under));
    }

    private static SpriteOrderKey[] Cycle(float bottom, float top) =>
    [
        Upright(3, new Vector2(0, 100), new Vector2(-30, 190), bottom, top),
        Upright(2, new Vector2(30, 80), new Vector2(50, 130), bottom, top),
        Upright(1, new Vector2(-10, 40), new Vector2(-60, 150), bottom, top)
    ];

    [Fact]
    public void Order_SpriteThatOnlyWaitsForACycle_IsDrawnAfterTheWholeCycle()
    {
        Assert.Equal([3, 1, 2, 4], Order([Flat(4, 200, -40f), .. Cycle(-80f, -50f)]));
    }

    [Fact]
    public void Order_SpriteThatACycleWaitsFor_IsDrawnBeforeTheWholeCycle()
    {
        Assert.Equal([4, 3, 1, 2], Order([Flat(4, 5, -40f), .. Cycle(-40f, 10f)]));
    }

    // the floor sprite has to cover sprite 3. Edges to sprite 2, which it cannot meet on screen, would close a cycle.
    [Theory]
    [InlineData(-10f, 5f, 20f, -40f, -20f)]
    // touching eye level
    [InlineData(-10f, 0f, 20f, -40f, -20f)]
    // the same, mirrored above the eye
    [InlineData(10f, -20f, -5f, 20f, 40f)]
    [InlineData(10f, -20f, 0f, 20f, 40f)]
    public void Order_SpriteAcrossTheHorizonFromAFloorSprite_DoesNotConstrainIt(
        float plane, float apartBottom, float apartTop, float hiddenBottom, float hiddenTop)
    {
        Assert.Equal([2, 3, 1], Order(
            Flat(1, 100, plane),
            Facing(2, 0, 80, apartBottom, apartTop),
            Facing(3, 0, 60, hiddenBottom, hiddenTop)));
    }

    [Fact]
    public void Order_UprightSpritesAcrossTheHorizon_KeepTheDepthOrderOfTheSort()
    {
        SpriteOrderKey above = Upright(1, new Vector2(-50, 60), new Vector2(50, 140), 5f, 20f);
        SpriteOrderKey below = Facing(2, -30, 90, -20f, -5f);

        Assert.Equal(1, SpriteOcclusion.Order(above, below));
        Assert.Equal([1, 2], Order(above, below));
    }

    // camera space values from a frame in which the wall sprite was drawn over sprites 268 and 267
    private static SpriteOrderKey[] SpritesPokingThroughAWallSprite()
    {
        SpriteOrderKey Poster(int id, float x, float depth, int left, int right) =>
            Upright(id, new Vector2(x - 39.75f, depth), new Vector2(x + 39.75f, depth), -80f, 22f)
                with { XLeft = left, XRight = right };

        // runs from in front of the eye to behind it, so its centre is nearer than every sprite
        SpriteOrderKey wall = Upright(248, new Vector2(-14.80899f, 104.74075f), new Vector2(120.7793f, -107.67351f), 0f, 115f)
            with { XLeft = 549, XRight = 1279 };

        return
        [
            Poster(269, -85.05705f, 155.55037f, 126, 453),
            Poster(268, -33.404366f, 74.630646f, 12, 694),
            Poster(267, 1.0307535f, 20.684166f, 0, 1279),
            wall
        ];
    }

    [Fact]
    public void Order_SpritesPokingThroughAWallSprite_AreDrawnOverIt()
    {
        Assert.Equal([269, 248, 268, 267], Order(SpritesPokingThroughAWallSprite()));
    }

    [Fact]
    public void Order_NoSprites_WritesNothing()
    {
        Assert.Empty(Order());
    }

    [Fact]
    public void Order_ReusedForFewerSprites_ForgetsEarlierConstraints()
    {
        Order([Flat(4, 200, -40f), .. Cycle(-80f, -50f)]);

        Assert.Equal([2, 1], Order(Facing(1, 0, 50), Facing(2, 0, 100)));
        Assert.Equal([3, 1, 2], Order(Flat(1, 100, -40f), Facing(2, 0, 80, -60f, 0f) with { XRight = 40 },
            Facing(3, 0, 60, -80f, -50f) with { XLeft = 60 }));
    }

    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 24)]
    [InlineData(3, 80)]
    public void Order_RandomSprites_GivesUpOnlyWhatACycleForces(int seed, int count)
    {
        Random random = new(seed);

        for (int run = 0; run < 100; run++)
        {
            SpriteOrderKey[] keys = [.. Enumerable.Range(0, count).Select(i => RandomKey(random, i))];
            SpriteOrderKey[] byDepth = [.. keys.Order(SpriteComparer.Instance)];
            List<SpriteConstraintGraphTests.Edge> edges = [];

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (byDepth[i].XRight < byDepth[j].XLeft || byDepth[j].XRight < byDepth[i].XLeft ||
                        (byDepth[i].Top <= 0f && byDepth[j].Bottom >= 0f) ||
                        (byDepth[j].Top <= 0f && byDepth[i].Bottom >= 0f))
                    {
                        continue;
                    }

                    int order = SpriteOcclusion.Order(byDepth[i], byDepth[j]);
                    bool isHard = order != 0;

                    if (!isHard)
                    {
                        order = SpriteOcclusion.OrderByDepth(byDepth[i], byDepth[j]);
                    }

                    (int first, int second) = order > 0 ? (byDepth[j].Id, byDepth[i].Id) : (byDepth[i].Id, byDepth[j].Id);

                    edges.Add(new(first, second, isHard));
                }
            }

            int[] drawn = Order(keys);

            Assert.Equal(Enumerable.Range(0, count), drawn.Order());

            bool[,] reaches = SpriteConstraintGraphTests.Closure(count, edges);
            bool[,] reachesByHard = SpriteConstraintGraphTests.Closure(count, edges.Where(e => e.IsHard));

            foreach (SpriteConstraintGraphTests.Edge edge in edges)
            {
                bool forcedOff = (edge.IsHard ? reachesByHard : reaches)[edge.Second, edge.First];

                Assert.True(forcedOff || Array.IndexOf(drawn, edge.First) < Array.IndexOf(drawn, edge.Second),
                    $"run {run}: {edge} in {string.Join(",", drawn)}");
            }
        }
    }

    private static SpriteOrderKey RandomKey(Random random, int id)
    {
        int left = random.Next(100);
        float height = random.Next(-4, 5) * 10f;
        Vector2 a = new(random.Next(-50, 50), random.Next(10, 200));
        Vector2 b = new(random.Next(-50, 50), random.Next(10, 200));

        SpriteOrderKey key = random.Next(4) == 0
            ? Flat(id, a.Y, height)
            : Upright(id, a, b, height, height + 30f);

        return key with { XLeft = left, XRight = left + random.Next(60) };
    }

    [Fact]
    public void Order_MoreThanSixtyFourSprites_AppliesConstraintsAcrossWords()
    {
        SpriteOrderKey[] keys =
        [
            Flat(0, 1, -40f),
            .. Enumerable.Range(1, 100).Select(i => Facing(i, 0, 1 + i))
        ];

        Assert.Equal(Enumerable.Range(1, 100).Reverse().Prepend(0), Order(keys));
    }
}
