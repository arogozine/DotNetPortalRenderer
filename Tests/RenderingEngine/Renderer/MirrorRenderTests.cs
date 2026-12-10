using RenderingEngine.Engine;
using RenderingEngine.MapLoader;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Renderer
{
    // AI Assisted: renders a square room with Doom textures, so a mirror can be checked end to end by the colours on screen
    [Collection("MirrorPools")]
    public unsafe class MirrorRenderTests
    {
        private const int Width = 320;
        private const int Height = 200;
        private const float Size = 256f;
        private const int CenterRow = Height / 2;

        // bright enough that a texture keeps its colour
        private const short Lit = 255;

        private static readonly BGRA Cyan = new(255, 255, 0);
        private static readonly BGRA Orange = new(0, 128, 255);

        private static GameTextureInfo Solid(BGRA color) => new()
        {
            Texture = new DoomTexture("solid", 64, 64, Enumerable.Repeat(color, 64 * 64).ToArray()),
            XOffset = 0,
            YOffset = 0,
            Alpha = 1f,
            XScale = null,
            YScale = null,
            Palette = 0,
            RenderingOptions = TextureRenderingOptions.None
        };

        // as wide as the wall, so it does not repeat: the left half of the texture is red and the right half is cyan
        private static GameTextureInfo TwoTone() => new()
        {
            Texture = new DoomTexture("twotone", (int)Size, 64,
                Enumerable.Range(0, (int)Size * 64).Select(i => (i % (int)Size) < (int)Size / 2 ? BGRA.Red : Cyan).ToArray()),
            XOffset = 0,
            YOffset = 0,
            Alpha = 1f,
            XScale = null,
            YScale = null,
            Palette = 0,
            RenderingOptions = TextureRenderingOptions.None
        };

        private static Line Wall(int id, Vector2 a, Vector2 b, GameTextureInfo texture, bool mirror = false) => new()
        {
            Id = id,
            PointA = new LineVector(id * 2, a),
            PointB = new LineVector((id * 2) + 1, b),
            SectorTo = mirror ? 0 : null,
            UpperTexture = null,
            // a mirror has no middle texture, which would be drawn over the reflection. Its lower texture only shows once the mirror is past the reflection limit.
            MiddleTexture = mirror ? null : texture,
            LowerTexture = mirror ? texture : null,
            UpperShade = Lit,
            LowerShade = Lit,
            IsMirror = mirror
        };

        /// <summary>
        /// A square room. Walls run clockwise, so the east wall (x = Size) is the first one. The west wall is two toned.
        /// </summary>
        private static RenderableSector[] CreateRoom(bool eastIsMirror, bool westIsMirror)
        {
            var sector = new MapSector
            {
                Id = 0,
                Settings = MapSectorSettings.None,
                Floor = 0,
                Ceiling = 128,
                FloorTexture = Solid(BGRA.Green),
                CeilingTexture = Solid(BGRA.Blue),
                FloorShade = Lit,
                CeilingShade = Lit
            };

            sector.Walls.Add(Wall(0, new Vector2(Size, Size), new Vector2(Size, 0), Solid(BGRA.White), eastIsMirror));
            sector.Walls.Add(Wall(1, new Vector2(Size, 0), new Vector2(0, 0), Solid(BGRA.Yellow)));
            sector.Walls.Add(Wall(2, new Vector2(0, 0), new Vector2(0, Size), westIsMirror ? Solid(BGRA.White) : TwoTone(), westIsMirror));
            sector.Walls.Add(Wall(3, new Vector2(0, Size), new Vector2(Size, Size), Solid(Orange)));

            RenderableSector[] sectors = [GameRenderStateLoader.ParseMapSector(sector)];
            GameRenderStateLoader.PrecomputeTextureProperties(sectors);

            return sectors;
        }

        // walls cache their rotation per frame number, so every render gets its own room
        private static uint[] Render(bool eastIsMirror, bool westIsMirror, float cos, int frames = 1)
        {
            RenderableSector[] sectors = CreateRoom(eastIsMirror, westIsMirror);

            using var cancellation = new CancellationTokenSource();
            var renderer = new DoomRenderer(Width, Height, cancellation.Token) { Sprites = [], Sectors = sectors };

            var player = new PortalPlayerSnapshot { Sector = 0, Sin = 0f, Cos = cos, X = Size / 2, Y = Size / 2, Z = 41f };
            var frame = new uint[Width * Height];

            for (int i = 0; i < frames; i++)
            {
                new ReadOnlySpan<uint>(renderer.DrawFrame(player), frame.Length).CopyTo(frame);
            }

            cancellation.Cancel();

            return frame;
        }

        private static bool Is(uint pixel, BGRA color)
        {
            var p = new BGRA(pixel);
            return Math.Abs(p.R - color.R) < 8 && Math.Abs(p.G - color.G) < 8 && Math.Abs(p.B - color.B) < 8;
        }

        /// <summary>
        /// The order red and cyan appear in along the middle row, left to right
        /// </summary>
        private static string TwoToneOrder(uint[] frame)
        {
            var order = new List<char>();

            for (int x = 0; x < Width; x++)
            {
                uint pixel = frame[(CenterRow * Width) + x];
                char c = Is(pixel, BGRA.Red) ? 'R' : Is(pixel, Cyan) ? 'C' : '\0';

                if (c != '\0' && (order.Count == 0 || order[^1] != c))
                {
                    order.Add(c);
                }
            }

            return new string(order.ToArray());
        }

        [Fact]
        public void Render_FacingTheMirror_ShowsTheWallBehindThePlayer()
        {
            uint[] frame = Render(eastIsMirror: true, westIsMirror: false, cos: 1f);

            Assert.True(Is(frame[(CenterRow * Width) + (Width / 2)], BGRA.Red) || Is(frame[(CenterRow * Width) + (Width / 2)], Cyan),
                "the far wall seen in the mirror is the west wall");
        }

        [Fact]
        public void Render_FacingAPlainWall_DoesNotShowTheWallBehindThePlayer()
        {
            uint[] frame = Render(eastIsMirror: false, westIsMirror: false, cos: 1f);

            Assert.DoesNotContain(frame, pixel => Is(pixel, BGRA.Red) || Is(pixel, Cyan));
        }

        [Fact]
        public void Render_Mirror_ShowsFloorAndCeilingOfTheReflectedRoom()
        {
            uint[] frame = Render(eastIsMirror: true, westIsMirror: false, cos: 1f);

            Assert.True(Is(frame[(Height - 2) * Width + (Width / 2)], BGRA.Green));
            Assert.True(Is(frame[(1 * Width) + (Width / 2)], BGRA.Blue));
        }

        [Fact]
        public void Render_Mirror_ShowsTheSideWallsOfTheReflectedRoom()
        {
            uint[] frame = Render(eastIsMirror: true, westIsMirror: false, cos: 1f);

            Assert.True(Is(frame[(CenterRow * Width) + 2], BGRA.Yellow) || Is(frame[(CenterRow * Width) + 2], Orange));
            Assert.True(Is(frame[(CenterRow * Width) + Width - 3], BGRA.Yellow) || Is(frame[(CenterRow * Width) + Width - 3], Orange));
        }

        [Fact]
        public void Render_Mirror_ReversesTheTextureOfTheWallItShows()
        {
            string direct = TwoToneOrder(Render(eastIsMirror: true, westIsMirror: false, cos: -1f));
            string reflected = TwoToneOrder(Render(eastIsMirror: true, westIsMirror: false, cos: 1f));

            Assert.Equal(2, direct.Length);
            Assert.Equal(new string(direct.Reverse().ToArray()), reflected);
        }

        [Fact]
        public void Render_FacingMirrors_StopsAtTheReflectionLimitAndStillDrawsTheFarthestMirrorAsAWall()
        {
            uint[] frame = Render(eastIsMirror: true, westIsMirror: true, cos: 1f);

            Assert.True(Is(frame[(CenterRow * Width) + (Width / 2)], BGRA.White));
        }

        [Fact]
        public void Render_SecondFrameWithCachedCopies_MatchesTheFirst()
        {
            uint[] first = Render(eastIsMirror: true, westIsMirror: false, cos: 1f);
            uint[] second = Render(eastIsMirror: true, westIsMirror: false, cos: 1f, frames: 2);

            Assert.Equal(TwoToneOrder(first), TwoToneOrder(second));
            Assert.Equal(first[(CenterRow * Width) + (Width / 2)], second[(CenterRow * Width) + (Width / 2)]);
        }
    }
}
