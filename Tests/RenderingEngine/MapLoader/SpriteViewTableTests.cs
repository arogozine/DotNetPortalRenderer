using RenderingEngine.MapLoader;

namespace Tests.RenderingEngine.MapLoader
{
    // AI Assisted
    public class SpriteViewTableTests
    {
        // Duke's animatesprites: 8 directions folded into viewType tiles, mirrored once past the half turn
        private static (int Tile, bool Mirrored) DukeView(int viewType, int k)
        {
            switch (viewType)
            {
                case 2:
                    return (k & 1, false);
                case 3:
                case 4:
                    k &= 7;
                    return k > 3 ? (7 - k, true) : (k, false);
                case 5:
                    return k > 4 ? (8 - k, true) : (k, false);
                case 7:
                    return k > 6 ? (12 - k, true) : (k, false);
                case 8:
                    return (k, false);
                default:
                    throw new ArgumentOutOfRangeException(nameof(viewType));
            }
        }

        [Theory]
        [InlineData(2, 8)]
        [InlineData(3, 16)]
        [InlineData(4, 16)]
        [InlineData(5, 8)]
        [InlineData(7, 12)]
        [InlineData(8, 8)]
        [InlineData(9, 16)]
        [InlineData(12, 12)]
        [InlineData(16, 16)]
        public void GetTiles_KnownViewType_ReturnsOneTilePerAngle(int viewType, int angles)
        {
            Assert.Equal(angles, SpriteViewTable.GetTiles(viewType).Length);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(6)]
        [InlineData(10)]
        [InlineData(32)]
        public void GetTiles_ViewTypeWithoutAngles_ReturnsEmpty(int viewType)
        {
            Assert.True(SpriteViewTable.GetTiles(viewType).IsEmpty);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(8)]
        public void Tables_MatchDukeTileAndMirrorSelection(int viewType)
        {
            ReadOnlySpan<byte> tiles = SpriteViewTable.GetTiles(viewType);

            for (int i = 0; i < tiles.Length; i++)
            {
                (int tile, bool mirrored) = DukeView(viewType, i);

                Assert.Equal(tile + 1, tiles[i]);
                Assert.Equal(mirrored, SpriteViewTable.IsMirrored(viewType, i));
            }
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void IsMirrored_SixteenAngleViewTypes_MirrorsSecondQuarterOfEachHalfTurn(int viewType)
        {
            bool[] expected = [false, false, false, false, true, true, true, true, false, false, false, false, true, true, true, true];

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], SpriteViewTable.IsMirrored(viewType, i));
            }
        }

        [Theory]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(9)]
        public void Tables_MirroredAngleShowsTheSameTileAsItsUnmirroredCounterpart(int viewType)
        {
            ReadOnlySpan<byte> tiles = SpriteViewTable.GetTiles(viewType);
            int count = tiles.Length;

            for (int i = 1; i < count; i++)
            {
                if (SpriteViewTable.IsMirrored(viewType, i))
                {
                    Assert.Equal(tiles[count - i], tiles[i]);
                    Assert.False(SpriteViewTable.IsMirrored(viewType, count - i));
                }
            }
        }
    }
}
