using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteConstraintGraphTests
{
    internal readonly record struct Edge(int First, int Second, bool IsHard = true);

    private readonly SpriteConstraintGraph _graph = new();

    private int[] Emit(int count, params Edge[] edges)
    {
        _graph.Reset(count);

        foreach (Edge edge in edges)
        {
            _graph.Add(edge.First, edge.Second, edge.IsHard);
        }

        int[] order = new int[count];
        _graph.Emit(order);
        return order;
    }

    [Fact]
    public void Emit_NoEdges_KeepsTheDepthOrder()
    {
        Assert.Equal([0, 1, 2, 3], Emit(4));
    }

    [Fact]
    public void Emit_ChainAgainstTheDepthOrder_FollowsTheChain()
    {
        Assert.Equal([2, 1, 0], Emit(3, new Edge(2, 1), new Edge(1, 0)));
    }

    [Fact]
    public void Emit_WaitingSprite_IsTakenAsSoonAsItIsReady()
    {
        Assert.Equal([1, 2, 0, 3], Emit(4, new Edge(2, 0)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Emit_SpriteThatOnlyWaitsForACycle_IsTakenAfterIt(bool isHard)
    {
        int[] order = Emit(4, new Edge(1, 2), new Edge(2, 3), new Edge(3, 1), new Edge(1, 0, isHard));

        Assert.Equal([1, 0, 2, 3], order);
    }

    [Fact]
    public void Emit_CycleWaitingForAnotherCycle_IsBrokenAfterIt()
    {
        int[] order = Emit(4,
            new Edge(0, 1), new Edge(1, 0),
            new Edge(2, 3), new Edge(3, 2),
            new Edge(2, 0));

        Assert.Equal([2, 3, 0, 1], order);
    }

    [Fact]
    public void Emit_CycleWithASoftEdge_GivesUpTheSoftEdge()
    {
        Assert.Equal([1, 2, 0], Emit(3, new Edge(0, 1, false), new Edge(1, 2), new Edge(2, 0)));
        Assert.Equal([2, 0, 1], Emit(3, new Edge(0, 1), new Edge(1, 2, false), new Edge(2, 0)));
    }

    [Fact]
    public void Emit_HardCycleInsideASoftOne_KeepsTheHardEdgeIntoTheHardCycle()
    {
        // 1 and 2 form a hard cycle, which 3 has to be drawn before. Only a soft edge leads back to 3.
        int[] order = Emit(4,
            new Edge(1, 2), new Edge(2, 1),
            new Edge(3, 1),
            new Edge(2, 3, false),
            new Edge(0, 3, false), new Edge(2, 0, false));

        Assert.True(Array.IndexOf(order, 3) < Array.IndexOf(order, 1), string.Join(",", order));
    }

    [Theory]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(200)]
    public void Emit_CycleThroughEverySprite_IsBrokenAtTheFarthest(int count)
    {
        Edge[] edges = [.. Enumerable.Range(0, count).Select(i => new Edge((i + 1) % count, i))];

        Assert.Equal(Enumerable.Range(1, count - 1).Reverse().Prepend(0), Emit(count, edges));
    }

    [Fact]
    public void Reset_AfterALargerGraph_ForgetsItsEdges()
    {
        Emit(100, [.. Enumerable.Range(0, 99).Select(i => new Edge(i + 1, i))]);

        Assert.Equal([0, 1, 2], Emit(3));
    }

    [Theory]
    [InlineData(1, 6, 0.6)]
    [InlineData(2, 12, 0.3)]
    [InlineData(3, 12, 0.9)]
    [InlineData(4, 70, 0.02)]
    [InlineData(5, 70, 0.1)]
    public void Emit_RandomEdges_GivesUpOnlyWhatACycleForces(int seed, int count, double density)
    {
        Random random = new(seed);

        for (int run = 0; run < 200; run++)
        {
            List<Edge> edges = [];

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (random.NextDouble() >= density)
                    {
                        continue;
                    }

                    bool isHard = random.Next(3) != 0;
                    edges.Add(random.Next(2) == 0 ? new Edge(i, j, isHard) : new Edge(j, i, isHard));
                }
            }

            int[] order = Emit(count, [.. edges]);

            Assert.Equal(Enumerable.Range(0, count), order.Order());

            bool[,] reaches = Closure(count, edges);
            bool[,] reachesByHard = Closure(count, edges.Where(e => e.IsHard));
            int[] position = new int[count];

            for (int slot = 0; slot < count; slot++)
            {
                position[order[slot]] = slot;
            }

            foreach (Edge edge in edges)
            {
                bool forcedOff = (edge.IsHard ? reachesByHard : reaches)[edge.Second, edge.First];

                Assert.True(forcedOff || position[edge.First] < position[edge.Second],
                    $"run {run}: {edge} in {string.Join(",", order)}");
            }
        }
    }

    internal static bool[,] Closure(int count, IEnumerable<Edge> edges)
    {
        bool[,] reaches = new bool[count, count];

        foreach (Edge edge in edges)
        {
            reaches[edge.First, edge.Second] = true;
        }

        for (int k = 0; k < count; k++)
        {
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    reaches[i, j] |= reaches[i, k] && reaches[k, j];
                }
            }
        }

        return reaches;
    }
}
