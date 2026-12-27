namespace RenderingEngine.Rendering.Threading;

/// <summary>
/// Splits the sectors queued for a depth between the two render threads.
/// AI Assisted.
/// </summary>
internal sealed class SectorQueuePartitioner
{
    private readonly SectorSet _seen = [];
    private readonly SectorSet _repeated = [];

    /// <summary>
    /// A sector queued more than once in a depth (reached through several portals) shares its wall state between
    /// those entries, so all of its entries are kept on thread A, in queue order. Mirrored copies are separate objects and
    /// need no such care. The remaining entries are split evenly.
    /// </summary>
    public void Partition(
        scoped ReadOnlySpan<NeighborsToRender> queue, List<NeighborsToRender> threadAQueue, List<NeighborsToRender> threadBQueue)
    {
        SectorSet seen = _seen;
        SectorSet repeated = _repeated;
        seen.Clear();
        repeated.Clear();

        for (int i = 0; i < queue.Length; i++)
        {
            int id = queue[i].Sector.Id;

            if (!seen.Add(id))
            {
                _ = repeated.Add(id);
            }
        }

        int uniqueForA = (queue.Length - CountRepeatedEntries(queue, repeated)) >> 1;
        int uniqueSeen = 0;

        for (int i = 0; i < queue.Length; i++)
        {
            if (repeated.Contains(queue[i].Sector.Id) || uniqueSeen++ < uniqueForA)
            {
                threadAQueue.Add(queue[i]);
            }
            else
            {
                threadBQueue.Add(queue[i]);
            }
        }
    }

    private static int CountRepeatedEntries(
        scoped ReadOnlySpan<NeighborsToRender> queue,
        SectorSet repeated)
    {
        int count = 0;

        for (int i = 0; i < queue.Length; i++)
        {
            if (repeated.Contains(queue[i].Sector.Id))
            {
                count++;
            }
        }

        return count;
    }
}
