using System.Collections;
using System.Numerics;

namespace RenderingEngine.Rendering;

/// <summary>
/// A set of sector ids, which are indices into the sector table. Clearing it keeps its memory.
/// AI Assisted
/// </summary>
internal sealed class SectorSet : IEnumerable<int>
{
    // a sector is in the set when its entry holds the current stamp
    private int[] _stamps = [];
    private int[] _ids = [];
    private int _stamp = 1;

    public int Count { get; private set; }

    /// <summary>the ids in the order they were added</summary>
    public ReadOnlySpan<int> Ids => _ids.AsSpan(0, Count);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(int id) => (uint)id < (uint)_stamps.Length && _stamps[id] == _stamp;

    /// <returns>false when the id was in the set already</returns>
    public bool Add(int id)
    {
        if (Contains(id))
        {
            return false;
        }

        if (id >= _stamps.Length)
        {
            int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)id + 1);
            Array.Resize(ref _stamps, capacity);
            Array.Resize(ref _ids, capacity);
        }

        _stamps[id] = _stamp;
        _ids[Count++] = id;

        return true;
    }

    public void Clear()
    {
        Count = 0;

        if (++_stamp == 0)
        {
            Array.Clear(_stamps);
            _stamp = 1;
        }
    }

    public IEnumerator<int> GetEnumerator() => new ArraySegment<int>(_ids, 0, Count).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
