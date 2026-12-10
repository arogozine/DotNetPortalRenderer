using RenderingEngine.Engine;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class MirroredViewSpritesTests
    {
        private static MirrorView View(int id) => new(id, null, Matrix3x2.Identity);

        [Fact]
        public void Record_GroupsRealSectorIdsPerView()
        {
            var sprites = new MirroredViewSprites();
            MirrorView first = View(1);
            MirrorView second = View(2);

            sprites.Record(first, 3);
            sprites.Record(second, 4);
            sprites.Record(first, 5);

            Assert.Equal([first, second], sprites.Views);
            Assert.Equal([3, 5], sprites.SectorIds[0].Order());
            Assert.Equal([4], sprites.SectorIds[1]);
        }

        [Fact]
        public void Record_SameViewAndSectorTwice_IsStoredOnce()
        {
            var sprites = new MirroredViewSprites();
            MirrorView view = View(1);

            sprites.Record(view, 3);
            sprites.Record(view, 3);

            Assert.Single(sprites.Views);
            Assert.Single(sprites.SectorIds[0]);
        }

        [Fact]
        public void BeginFrame_ForgetsViewsAndSectors()
        {
            var sprites = new MirroredViewSprites();
            sprites.Record(View(1), 3);

            sprites.BeginFrame();

            Assert.Empty(sprites.Views);
            Assert.Empty(sprites.SectorIds);
        }

        [Fact]
        public void Record_AfterBeginFrame_DoesNotSeeSectorsOfThePreviousFrame()
        {
            var sprites = new MirroredViewSprites();
            sprites.Record(View(1), 3);
            sprites.BeginFrame();

            sprites.Record(View(2), 4);

            Assert.Equal([4], sprites.SectorIds[0]);
        }

        [Fact]
        public void Record_SameViewInTheNextFrame_StartsFromAnEmptySet()
        {
            var sprites = new MirroredViewSprites();
            MirrorView view = View(1);
            sprites.Record(view, 3);
            sprites.BeginFrame();

            sprites.Record(view, 4);

            Assert.Equal([4], sprites.SectorIds[0]);
        }
    }
}
