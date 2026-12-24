// TEMP sprite dump, commented out for now
// using SoftwareRendererModels.FixedState;
// using SoftwareRendererModels.RenderState;
// using RenderingEngine.Rendering.Memory;
// using System.Globalization;
// using System.Text;
// using Tooling;
//
// namespace RenderingEngine.Rendering.Sprites;
//
// /// <summary>
// /// TEMP sprite dump: writes what one frame knew about its sprites and the order it drew them in.
// /// AI Assisted.
// /// </summary>
// internal sealed class SpriteDump
// {
//     private static volatile bool _requested;
//
//     private readonly StringBuilder _text = new();
//     private readonly StringBuilder _layers = new();
//     private readonly HashSet<RenderableSprite> _drawn = [];
//     private readonly List<(string Name, RenderableSprite[] Sprites)> _views = [];
//     private SpriteFrameBuffer _frames = null!;
//     private RenderableSector[] _sectors = [];
//
//     private SpriteDump() { }
//
//     public static void Request() => _requested = true;
//
//     public static SpriteDump? TryBegin(PlayerFrame player, int width, int height)
//     {
//         if (!_requested)
//         {
//             return null;
//         }
//
//         _requested = false;
//
//         SpriteDump dump = new();
//         dump.Line($"player x={player.X} y={player.Y} z={player.Z} angle={player.Angle} yaw={player.Yaw} sector={player.Sector}");
//         dump.Line($"screen {width}x{height}");
//
//         return dump;
//     }
//
//     /// <summary>the sorted sprites of one view. Written by <see cref="Save"/>, when it is known which were drawn.</summary>
//     public void View(string name, ReadOnlySpan<RenderableSprite> sprites, SpriteFrameBuffer frames, RenderableSector[] sectors)
//     {
//         _views.Add((name, sprites.ToArray()));
//         _frames = frames;
//         _sectors = sectors;
//     }
//
//     // the drawn sprites of one view in sorted order, and how each pair that shares columns is related
//     private void Write(string name, RenderableSprite[] sorted)
//     {
//         SpriteFrameBuffer frames = _frames;
//         RenderableSector[] sectors = _sectors;
//         RenderableSprite[] sprites = [.. sorted.Where(_drawn.Contains)];
//
//         Line($"\n=== {name}: {sorted.Length} sorted, {sprites.Length} drawn and listed here in sorted order (first is drawn first)");
//
//         SpriteOrderKey[] keys = new SpriteOrderKey[sprites.Length];
//
//         for (int i = 0; i < sprites.Length; i++)
//         {
//             RenderableSprite sprite = sprites[i];
//             ref SpriteFrame frame = ref frames.For(sprite);
//             keys[i] = SpriteDepthSorter.CreateKey(sprite, in frame);
//
//             string sides = sprite switch
//             {
//                 RenderableWallSprite wall => $" twoSided={wall.TwoSided}",
//                 RenderableFloorSprite floor => $" oneSided={floor.OneSided} visibleFromBelow={floor.VisibleFromBelow}",
//                 _ => ""
//             };
//
//             Line($"#{i} {Label(sprite)} index={sprite.Index} sector={sprite.SectorId} sectorFloor={sectors[sprite.SectorId].Floor}{sides}");
//             Line($"    world location={sprite.Location} a={frame.PointA} b={frame.PointB} height={sprite.Height} angle={sprite.Angle} length={frame.Length}");
//             Line($"    camera centre={frame.Rotated} r1={frame.R1} r2={frame.R2} depth min={frame.DistanceMin} max={frame.DistanceMax}");
//             Line($"    eye-relative bottom={frame.SortBottom} top={frame.SortTop}");
//             Line($"    screen x={frame.XLeft}..{frame.XRight} yLeft={frame.YLeftCeil}..{frame.YLeftFloor} yRight={frame.YRightCeil}..{frame.YRightFloor} flipped={frame.Flipped}");
//
//             GameTextureInfo texture = frame.Texture;
//             Line($"    texture={texture.Name} {texture.Width}x{texture.Height} scale={texture.XScale},{texture.YScale} offset={texture.XOffset},{texture.YOffset} alpha={texture.Alpha} options={texture.RenderingOptions}");
//         }
//
//         Line($"--- pairs of {name} that share columns (i sorts as farther than j by depth)");
//         ArraySortHelper.Sort(keys.AsSpan(), SpriteComparer.Instance);
//
//         for (int i = 0; i < keys.Length; i++)
//         {
//             for (int j = i + 1; j < keys.Length; j++)
//             {
//                 SpriteOrderKey far = keys[i];
//                 SpriteOrderKey near = keys[j];
//
//                 if (far.XRight < near.XLeft || near.XRight < far.XLeft)
//                 {
//                     continue;
//                 }
//
//                 string relation = SpriteDepthSorter.OnOppositeSidesOfTheHorizon(in far, in near)
//                     ? "not constrained (opposite sides of the horizon)"
//                     : SpriteOcclusion.Order(in far, in near) switch
//                     {
//                         < 0 => "planes: i before j",
//                         > 0 => "planes: j before i",
//                         _ => SpriteOcclusion.OrderByDepth(in far, in near) > 0 ? "depth only: j before i" : "depth only: i before j"
//                     };
//
//                 Line($"i={Label(far.Sprite)} j={Label(near.Sprite)}: {relation}");
//             }
//         }
//
//         Text("");
//     }
//
//     public void Layer(int renderDepth) => _layers.AppendLine(CultureInfo.InvariantCulture, $"layer renderDepth={renderDepth}");
//
//     public void Draw(RenderableSprite sprite)
//     {
//         _ = _drawn.Add(sprite);
//         _layers.AppendLine(CultureInfo.InvariantCulture, $"    draw {Label(sprite)}");
//     }
//
//     public void DrawTransparentWall(RenderWindowWallSnapshot wall) =>
//         _layers.AppendLine(CultureInfo.InvariantCulture, $"    draw transparent wall depth={wall.Depth} x={wall.XLeft}..{wall.XRight}");
//
//     public void Save()
//     {
//         foreach ((string name, RenderableSprite[] sprites) in _views)
//         {
//             Write(name, sprites);
//         }
//
//         _text.AppendLine("=== draw calls, in order").Append(_layers);
//
//         string path = Path.Combine(AppContext.BaseDirectory, $"sprite-dump-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
//         File.WriteAllText(path, _text.ToString());
//         AsyncLogger.Default.AddLog(LogSeverity.Info, $"Sprite dump written to {path}");
//         Console.WriteLine($"Sprite dump written to {path}");
//     }
//
//     private static string Label(RenderableSprite sprite)
//     {
//         string kind = sprite switch
//         {
//             RenderableWallSprite => "wall",
//             RenderableFloorSprite => "floor",
//             _ => "basic"
//         };
//
//         return sprite.Index >= 0 ? $"{kind}:{sprite.Id}" : $"{kind}:{sprite.Id}(mirrored)";
//     }
//
//     private void Line(FormattableString line) => _text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
//
//     private void Text(string line) => _text.AppendLine(line);
// }
