using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Walls;

/// <summary>AI Assisted: orders walls from closest to furthest</summary>
internal sealed class WallOrdering
{
    private WallEnds[] _ends = new WallEnds[32]; // AI Assisted
    private WallBunch[] _bunches = new WallBunch[32]; // AI Assisted
    private RenderableWall[] _chained = new RenderableWall[32]; // AI Assisted
    private int[] _successors = new int[32]; // AI Assisted
    private bool[] _hasPredecessor = new bool[32]; // AI Assisted
    private RenderableWall[] _visible = new RenderableWall[8];
    private readonly RenderContext _context;

    public WallOrdering(RenderContext context)
    {
        _context = context;
    }

    public Span<RenderableWall> OrderFrontToBack(ReadOnlySpan<RenderableWall> walls)
    {
        Span<WallBunch> bunches = BuildBunches(walls);

        return OrderByClosestBunch(bunches, walls.Length);
    }

    /// <summary>
    /// AI Assisted: a bunch is a chain of walls joined end to start that only advances left to right on screen,
    /// so its walls can never hide each other. Walls are stored contiguously per bunch in <see cref="_chained"/>.
    /// </summary>
    private Span<WallBunch> BuildBunches(ReadOnlySpan<RenderableWall> walls)
    {
        int count = walls.Length;

        if (_chained.Length < count)
        {
            int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)count);
            _bunches = new WallBunch[capacity];
            _chained = new RenderableWall[capacity];
            _ends = new WallEnds[capacity];
            _successors = new int[capacity];
            _hasPredecessor = new bool[capacity];
        }

        Span<WallEnds> ends = _ends.AsSpan(0, count);
        for (int i = 0; i < count; i++)
        {
            ends[i] = new WallEnds(in _context.WallFrames.For(walls[i]));
        }

        Span<int> successors = _successors.AsSpan(0, count);
        Span<bool> hasPredecessor = _hasPredecessor.AsSpan(0, count);
        successors.Fill(-1);
        hasPredecessor.Clear();

        // sector walls are not guaranteed to be in loop order, so search for each successor
        for (int i = 0; i < count; i++)
        {
            ref readonly WallEnds wall = ref ends[i];

            for (int n = 0; n < count; n++)
            {
                ref readonly WallEnds next = ref ends[n];

                if (n != i && !hasPredecessor[n] && Vector2.DistanceSquared(wall.R2, next.R1) < 1e-6f && // AI Assisted: tolerance for mirrored copies
                     next.XLeft > wall.XRight)
                {
                    successors[i] = n;
                    hasPredecessor[n] = true;
                    break;
                }
            }
        }

        int bunchCount = 0;
        int length = 0;

        for (int i = 0; i < count; i++)
        {
            if (hasPredecessor[i])
            {
                continue;
            }

            int start = length;
            int last = i;

            for (int w = i; w >= 0; w = successors[w])
            {
                _chained[length++] = walls[w];
                last = w;
            }

            _bunches[bunchCount++] = new WallBunch(start, length - start, ends[i].XLeft, ends[last].XRight);
        }

        // XLeft never decreases along a chain and a cycle would need it to, except for zero width walls
        for (int i = 0; length < count && i < count; i++)
        {
            if (_chained.AsSpan(0, length).Contains(walls[i]))
            {
                continue;
            }

            _chained[length] = walls[i];
            _bunches[bunchCount++] = new WallBunch(length++, 1, ends[i].XLeft, ends[i].XRight);
        }

        return _bunches.AsSpan(0, bunchCount);
    }

    // AI Assisted
    private Span<RenderableWall> OrderByClosestBunch(Span<WallBunch> bunches, int wallCount)
    {
        if (_visible.Length < wallCount)
        {
            Array.Resize(ref _visible, wallCount);
        }

        int length = 0;

        while (!bunches.IsEmpty)
        {
            int closest = FindClosestBunch(bunches);
            WallBunch bunch = bunches[closest];

            _chained.AsSpan(bunch.Start, bunch.Count).CopyTo(_visible.AsSpan(length));
            length += bunch.Count;

            bunches[closest] = bunches[^1];
            bunches = bunches[..^1];
        }

        return _visible.AsSpan(0, length);
    }

    /// <summary>
    /// AI Assisted: Build's selection pass. "In front of" is only a partial order, so bunches that could not be
    /// compared with the current best are revisited whenever the best changes.
    /// </summary>
    private int FindClosestBunch(Span<WallBunch> bunches)
    {
        int closest = 0;
        bunches[0].Compared = true;

        for (int i = 1; i < bunches.Length; i++)
        {
            int order = CompareBunches(bunches[i], bunches[closest]);
            bunches[i].Compared = order != 0;

            if (order < 0)
            {
                closest = i;
            }
        }

        for (int i = 0; i < bunches.Length; i++)
        {
            if (bunches[i].Compared)
            {
                continue;
            }

            int order = CompareBunches(bunches[i], bunches[closest]);

            if (order == 0)
            {
                continue;
            }

            bunches[i].Compared = true;

            if (order < 0)
            {
                closest = i;
                i = -1;
            }
        }

        return closest;
    }

    // AI Assisted: negative when a is in front, positive when b is in front, zero when undecided
    private int CompareBunches(in WallBunch a, in WallBunch b)
    {
        if (a.XRight < b.XLeft || b.XRight < a.XLeft)
        {
            return 0;
        }

        return a.XLeft >= b.XLeft ?
            WallComparer.Compare(_chained[a.Start], FindWallAtColumn(b, a.XLeft), _context.WallFrames) :
            WallComparer.Compare(FindWallAtColumn(a, b.XLeft), _chained[b.Start], _context.WallFrames);
    }

    // AI Assisted
    private RenderableWall FindWallAtColumn(in WallBunch bunch, int x)
    {
        int last = bunch.Start + bunch.Count - 1;
        int i = bunch.Start;

        while (i < last && _context.WallFrames.For(_chained[i]).XRight < x)
        {
            i++;
        }

        return _chained[i];
    }

    // AI Assisted: the frame values the bunch search reads, copied once per call
    private readonly struct WallEnds
    {
        public readonly Vector2 R1;
        public readonly Vector2 R2;
        public readonly int XLeft;
        public readonly int XRight;

        public WallEnds(in WallFrame frame)
        {
            R1 = frame.R1;
            R2 = frame.R2;
            XLeft = frame.XLeft;
            XRight = frame.XRight;
        }
    }

    // AI Assisted
    private struct WallBunch
    {
        public readonly int Start;
        public readonly int Count;
        public readonly int XLeft;
        public readonly int XRight;
        public bool Compared;

        public WallBunch(int start, int count, int xLeft, int xRight)
        {
            Start = start;
            Count = count;
            XLeft = xLeft;
            XRight = xRight;
            Compared = false;
        }
    }
}
