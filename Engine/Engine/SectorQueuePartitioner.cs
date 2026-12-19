using SoftwareRendererModels;

namespace RenderingEngine.Engine
{
    /// <summary>
    /// AI Assisted: splits the sectors queued for a depth between the two render threads
    /// </summary>
    internal static class SectorQueuePartitioner
    {
        [ThreadStatic]
        private static HashSet<RenderableSector>? _seen;
        
        [ThreadStatic]
        private static HashSet<RenderableSector>? _repeated;

        /// <summary>
        /// A sector object queued more than once in a depth (reached through several portals) shares its wall state between
        /// those entries, so all of its entries are kept on thread A, in queue order. Mirrored copies are separate objects and
        /// need no such care. The remaining entries are split evenly.
        /// </summary>
        public static void Partition(
            ReadOnlySpan<NeighborsToRender> queue, List<NeighborsToRender> threadAQueue, List<NeighborsToRender> threadBQueue)
        {
            HashSet<RenderableSector> seen = _seen ??= [];
            HashSet<RenderableSector> repeated = _repeated ??= [];
            seen.Clear();
            repeated.Clear();

            for (int i = 0; i < queue.Length; i++)
            {
                RenderableSector sector = queue[i].Sector;

                if (!seen.Add(sector))
                {
                    _ = repeated.Add(sector);
                }
            }

            int uniqueForA = (queue.Length - CountRepeatedEntries(queue, repeated)) >> 1;
            int uniqueSeen = 0;

            for (int i = 0; i < queue.Length; i++)
            {
                if (repeated.Contains(queue[i].Sector) || uniqueSeen++ < uniqueForA)
                {
                    threadAQueue.Add(queue[i]);
                }
                else
                {
                    threadBQueue.Add(queue[i]);
                }
            }

            static int CountRepeatedEntries(ReadOnlySpan<NeighborsToRender> queue, HashSet<RenderableSector> repeated)
            {
                int count = 0;

                for (int i = 0; i < queue.Length; i++)
                {
                    if (repeated.Contains(queue[i].Sector))
                    {
                        count++;
                    }
                }

                return count;
            }
        }
    }
}
