using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    [Collection("MirrorPools")] // AI Assisted: shares the static object pools with the renderer tests
    public class WallOcclusionTests
    {
        private const int ParentWallId = 1;

        // faces +Y, so world and rotated coordinates are identical
        private static readonly PortalPlayerSnapshot Player = new() { Sin = 1f, Cos = 0f, X = 0f, Y = 0f, Z = 0f };

        private static int[] Visible(int sectorViewId, params RenderableWall[] parents)
        {
            RenderableSector sector = WallTestFactory.CreateSector(id: 5, wallCount: 2, mirrorViewId: sectorViewId);
            _ = WallTestFactory.AddWall(sector, 0, new Vector2(-3, 10), new Vector2(-1, 10));
            _ = WallTestFactory.AddWall(sector, ParentWallId, new Vector2(1, 10), new Vector2(3, 10));

            var entry = new NeighborsToRender();
            entry.Initialize(sector);

            return WallTestFactory.CreateHelper()
                .DetermineWallsToRender(sector, parents, entry, Player, frame: 1)
                .ToArray().Select(w => w.Id).Order().ToArray();
        }

        private static RenderableWall Parent(int sectorViewId, bool mirror) =>
            WallTestFactory.CreateWall(WallTestFactory.CreateSector(id: 9, mirrorViewId: sectorViewId), ParentWallId,
                new Vector2(1, 5), new Vector2(3, 5), sectorTo: 5, mirror: mirror);

        [Fact]
        public void DetermineWallsToRender_ParentInTheSameView_HidesItsOwnCopy()
        {
            Assert.Equal([0], Visible(sectorViewId: 0, Parent(sectorViewId: 0, mirror: false)));
        }

        [Fact]
        public void DetermineWallsToRender_ParentInTheSameMirroredView_HidesItsOwnCopy()
        {
            Assert.Equal([0], Visible(sectorViewId: 2, Parent(sectorViewId: 2, mirror: false)));
        }

        [Fact]
        public void DetermineWallsToRender_PortalParentFromAnotherView_KeepsTheWall()
        {
            Assert.Equal([0, ParentWallId], Visible(sectorViewId: 2, Parent(sectorViewId: 0, mirror: false)));
        }

        [Fact]
        public void DetermineWallsToRender_MirrorJustLookedThrough_HidesItsOwnCopy()
        {
            Assert.Equal([0], Visible(sectorViewId: 2, Parent(sectorViewId: 0, mirror: true)));
        }

        [Fact]
        public void DetermineWallsToRender_MirrorSeenThroughAnEarlierMirror_KeepsTheWall()
        {
            RenderableWall earlierMirror = Parent(sectorViewId: 0, mirror: true);
            RenderableWall lastPortal = WallTestFactory.CreateWall(WallTestFactory.CreateSector(id: 8), 77,
                new Vector2(1, 5), new Vector2(3, 5), sectorTo: 5);

            Assert.Equal([0, ParentWallId], Visible(sectorViewId: 2, earlierMirror, lastPortal));
        }
    }
}
