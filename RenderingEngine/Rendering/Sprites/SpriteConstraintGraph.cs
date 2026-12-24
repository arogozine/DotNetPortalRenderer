using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// "Drawn before" constraints between sprites, numbered from the farthest. A hard edge comes from the planes
/// of a pair, a soft edge only from their depths. In a cycle a soft edge is given up before a hard one, and
/// no edge is given up unless both of its ends are in one cycle.
/// AI Assisted.
/// </summary>
internal sealed class SpriteConstraintGraph
{
    private const int Emitted = -1;

    // bit matrices: bit j of row i is set when i is drawn before j
    private ulong[] _edges = [];
    private ulong[] _hardEdges = [];

    private int[] _waitingFor = [];
    private int[] _pending = [];
    private ulong[] _ancestors = [];
    private ulong[] _descendants = [];

    private int _count;
    private int _stride;

    public void Reset(int count)
    {
        _count = count;
        _stride = (count + 63) >> 6;

        if (_waitingFor.Length < count)
        {
            Array.Resize(ref _waitingFor, count);
            Array.Resize(ref _pending, count);
            Array.Resize(ref _ancestors, _stride);
            Array.Resize(ref _descendants, _stride);
        }

        int size = count * _stride;

        if (_edges.Length < size)
        {
            Array.Resize(ref _edges, size);
            Array.Resize(ref _hardEdges, size);
        }

        _waitingFor.AsSpan(0, count).Clear();
        _edges.AsSpan(0, size).Clear();
        _hardEdges.AsSpan(0, size).Clear();
    }

    /// <summary>adds an edge. A pair takes at most one.</summary>
    public void Add(int first, int second, bool isHard)
    {
        int word = first * _stride + (second >> 6);
        ulong bit = 1UL << second;

        _edges[word] |= bit;

        if (isHard)
        {
            _hardEdges[word] |= bit;
        }

        _waitingFor[second]++;
    }

    /// <summary>writes the sprite numbers in drawing order, the farthest first where the edges allow. Consumes the edges.</summary>
    public void Emit(scoped Span<int> order)
    {
        int first = 0;

        for (int slot = 0; slot < _count; slot++)
        {
            while (_waitingFor[first] == Emitted)
            {
                first++;
            }

            int next = _waitingFor.AsSpan(first, _count - first).IndexOf(0);
            next = next < 0 ? BreakCycle(first) : first + next;

            order[slot] = next;
            Release(next);
        }
    }

    private void Release(int node)
    {
        _waitingFor[node] = Emitted;

        ReadOnlySpan<ulong> row = _edges.AsSpan(node * _stride, _stride);

        for (int word = 0; word < row.Length; word++)
        {
            for (ulong bits = row[word]; bits != 0; bits &= bits - 1)
            {
                int after = (word << 6) + BitOperations.TrailingZeroCount(bits);

                // already emitted if it was taken to break a cycle
                if (_waitingFor[after] > 0)
                {
                    _waitingFor[after]--;
                }
            }
        }
    }

    // every sprite left waits for another. Picks one of a cycle that waits for nothing outside of it.
    private int BreakCycle(int farthest)
    {
        FindSourceComponent(farthest, _edges);

        // one that is held back by soft edges only
        for (int i = farthest; i < _count; i++)
        {
            if (Contains(_ancestors, i) && !HasHardPredecessor(i))
            {
                return i;
            }
        }

        // the hard edges alone form a cycle
        FindSourceComponent(First(_ancestors), _hardEdges);

        return First(_ancestors);
    }

    // leaves in _ancestors a strongly connected component, reaching back from start, that no edge leads into
    private void FindSourceComponent(int start, ulong[] edges)
    {
        while (true)
        {
            Reach(start, edges, backwards: true, _ancestors);
            Reach(start, edges, backwards: false, _descendants);

            int outside = -1;

            for (int word = 0; word < _stride && outside < 0; word++)
            {
                ulong bits = _ancestors[word] & ~_descendants[word];

                if (bits != 0)
                {
                    outside = (word << 6) + BitOperations.TrailingZeroCount(bits);
                }
            }

            if (outside < 0)
            {
                return;
            }

            start = outside;
        }
    }

    private void Reach(int start, ulong[] edges, bool backwards, ulong[] reached)
    {
        reached.AsSpan(0, _stride).Clear();
        reached[start >> 6] |= 1UL << start;

        _pending[0] = start;
        int pending = 1;

        while (pending > 0)
        {
            int node = _pending[--pending];

            for (int i = 0; i < _count; i++)
            {
                if (_waitingFor[i] == Emitted || Contains(reached, i))
                {
                    continue;
                }

                if (backwards ? HasEdge(edges, i, node) : HasEdge(edges, node, i))
                {
                    reached[i >> 6] |= 1UL << i;
                    _pending[pending++] = i;
                }
            }
        }
    }

    private bool HasHardPredecessor(int node)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_waitingFor[i] != Emitted && HasEdge(_hardEdges, i, node))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasEdge(ulong[] edges, int first, int second) =>
        (edges[first * _stride + (second >> 6)] & (1UL << second)) != 0;

    private static bool Contains(ulong[] set, int node) => (set[node >> 6] & (1UL << node)) != 0;

    private int First(ulong[] set)
    {
        int word = set.AsSpan(0, _stride).IndexOfAnyExcept(0UL);

        return (word << 6) + BitOperations.TrailingZeroCount(set[word]);
    }
}
