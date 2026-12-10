using RenderingEngine.Engine;
using SoftwareRendererModels;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class SectorQueuePartitionerTests
    {
        private static NeighborsToRender Entry(RenderableSector sector)
        {
            var entry = new NeighborsToRender();
            entry.Initialize(sector);
            return entry;
        }

        private static RenderableSector[] Sectors(int count) =>
            Enumerable.Range(1, count).Select(id => WallTestFactory.CreateSector(id)).ToArray();

        private static int[] Ids(List<NeighborsToRender> list) => list.Select(e => e.Sector.Id).ToArray();

        [Fact]
        public void Partition_DistinctSectors_SplitsEvenlyInQueueOrder()
        {
            RenderableSector[] s = Sectors(4);
            NeighborsToRender[] queue = [Entry(s[0]), Entry(s[1]), Entry(s[2]), Entry(s[3])];
            var threadA = new List<NeighborsToRender>();
            var threadB = new List<NeighborsToRender>();

            SectorQueuePartitioner.Partition(queue, threadA, threadB);

            Assert.Equal([1, 2], Ids(threadA));
            Assert.Equal([3, 4], Ids(threadB));
        }

        [Fact]
        public void Partition_SameSectorObjectQueuedTwice_KeepsBothEntriesOnThreadA()
        {
            RenderableSector[] s = Sectors(5);
            NeighborsToRender[] queue = [Entry(s[0]), Entry(s[1]), Entry(s[2]), Entry(s[2]), Entry(s[3]), Entry(s[4])];
            var threadA = new List<NeighborsToRender>();
            var threadB = new List<NeighborsToRender>();

            SectorQueuePartitioner.Partition(queue, threadA, threadB);

            Assert.Equal(2, threadA.Count(e => e.Sector.Id == 3));
            Assert.DoesNotContain(threadB, e => e.Sector.Id == 3);
        }

        [Fact]
        public void Partition_MirroredCopyOfTheSameSector_IsASeparateEntry()
        {
            RenderableSector real = WallTestFactory.CreateSector(7);
            RenderableSector copy = WallTestFactory.CreateSector(70);

            NeighborsToRender[] queue = [Entry(real), Entry(copy)];
            var threadA = new List<NeighborsToRender>();
            var threadB = new List<NeighborsToRender>();

            SectorQueuePartitioner.Partition(queue, threadA, threadB);

            Assert.Single(threadA);
            Assert.Single(threadB);
        }

        [Fact]
        public void Partition_EveryEntryAssignedExactlyOnce()
        {
            RenderableSector[] s = Sectors(4);
            NeighborsToRender[] queue = [Entry(s[2]), Entry(s[0]), Entry(s[2]), Entry(s[1]), Entry(s[3])];
            var threadA = new List<NeighborsToRender>();
            var threadB = new List<NeighborsToRender>();

            SectorQueuePartitioner.Partition(queue, threadA, threadB);

            Assert.Equal([1, 2, 3, 3, 4], Ids(threadA).Concat(Ids(threadB)).Order().ToArray());
        }
    }
}
