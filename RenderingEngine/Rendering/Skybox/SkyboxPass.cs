using RenderingEngine.Rendering.Textures;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using System.Runtime.Intrinsics;
using Tooling;
using System.Runtime.Intrinsics.X86;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Skybox;

// AI Assisted
// skies of ceilings, floors and walls
internal sealed unsafe class SkyboxPass
{
    private readonly int _pixelWidth;
    private readonly int _pixelHeight;
    private readonly float* _columnAngles;
    private readonly void* _buffer;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly GameRules _rules;

    public SkyboxPass(FrameResources resources, GameRules rules)
    {
        _pixelWidth = resources.PixelWidth;
        _pixelHeight = resources.PixelHeight;
        _columnAngles = resources.ColumnAngles;
        _buffer = resources.Buffer;
        _textures = resources.Textures;
        _rules = rules;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    public void RenderSkyboxVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        GameTextureInfo textureInfo = state.CeilingTexture;
        GameTexture texture = textureInfo.Texture;

        ref readonly uint ceilingTextureRef = ref _textures.GetBinaryRef<uint>(texture, textureInfo.Palette, state.CeilingShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;
        
        int* wallStartPtr = _rows.TopPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            DrawSky(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                ceilingStartPtr, wallStartPtr,
                ceilingStartPtr, floorEndPtr,
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public void RenderSkyboxFloorVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        GameTextureInfo textureInfo = state.FloorTexture;
        GameTexture texture = textureInfo.Texture;

        ref readonly uint floorTextureRef = ref _textures.GetBinaryRef<uint>(texture, textureInfo.Palette, state.FloorShade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;
        
        int* wallEndPtr = _rows.BottomPtr;
        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (Sse.IsSupported)
            {
                Sse.Prefetch2(texturePtr);
            }

            DrawSky(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderFloor,
                screenPtr, texturePtr, sectorFromX, sectorToX,
                wallEndPtr, floorEndPtr,
                ceilingStartPtr, floorEndPtr,
                texture.Width, texture.Height, scratch.RunsPtr);
        }
    }

    public void DrawBasicSkyboxWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        ColumnScratch scratch)
    {
        int* wallStartPtr = _rows.TopPtr;
        int* wallEndPtr = _rows.BottomPtr;

        MapWall wall = renderableWall.Wall;
        Debug.Assert(wall.MiddleTexture != null);
        DrawBasicSkyboxWall(in frame, renderableWall, wallStartPtr, wallEndPtr, wall.MiddleTexture, scratch);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        Span<RenderColumnStatus> status = _window.Status;
        status[wallFromX..(wallToX + 1)].Fill(RenderColumnStatus.FinishedRendering);
    }

    public void DrawBasicSkyboxWall(
        in FrameContext frame,
        RenderablePortalWall renderableWall,
        int* wallStartPtr, int* wallEndPtr,
        GameTextureInfo wallTexture,
        ColumnScratch scratch)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        MapWall wall = renderableWall.Wall;
        short shade = wall.Shade ?? frame.Sectors.StateOf(wall.Sector).WallShade;
        ref readonly uint wallTextureRef = ref _textures.GetBinaryRef<uint>(wallTexture.Texture, wallTexture.Palette, shade, TextureTransform.Normal);

        uint* screenPtr = (uint*)_buffer;

        int* ceilingStartPtr = _window.CeilingStartPtr;
        int* floorEndPtr = _window.FloorEndPtr;

        fixed (uint* texturePtr = &wallTextureRef)
        {
            DrawSky(in frame, RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall,
                screenPtr, texturePtr, wallFromX, wallToX,
                wallStartPtr, wallEndPtr,
                ceilingStartPtr, floorEndPtr,
                wallTexture.Width, wallTexture.Height, scratch.RunsPtr);
        }
    }

    private void DrawSky(in FrameContext frame,
        RenderColumnStatus renderColumnStatus,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFromX, int sectorToX,
        int* fromYPtr, int* toYPtr,
        int* ceilingStartPtr, int* floorEndPtr,
        int textureWidth,
        int textureHeight,
        ushort* runsPtr)
    {
        float yTextureIncr = ((float)textureHeight) / _pixelHeight;

        int length = sectorToX - sectorFromX + 1;  // inclusive column count
        Span<ushort> repeatedCount = new(runsPtr, length);
        RenderColumnStatus* status = _window.StatusPtr;

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            repeatedCount[x - sectorFromX] = status[x].HasFlag(renderColumnStatus) ? (ushort)length : (ushort)0;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        if (SharedHelpers.IsPowerOfTwo(textureWidth))
        {
            RenderSkybox<PowerOfTwoWrap>(frame.Eye.Angle, _rules.SkyRepeatCount, runsPtr, _columnAngles, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, _pixelWidth, textureWidth, yTextureIncr);
        }
        else
        {
            RenderSkybox<ModuloWrap>(frame.Eye.Angle, _rules.SkyRepeatCount, runsPtr, _columnAngles, screenPtr, texturePtr, sectorFromX, sectorToX, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr, _pixelWidth, textureWidth, yTextureIncr);
        }
    }

    /// <summary>draws sky columns, wrapping the texture column by <typeparamref name="TWrap"/></summary>
    public static void RenderSkybox<TWrap>(float viewAngle,
        int repeatCount,
        ushort* repeatedCount,
        float* angleCachePtr,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFromX, int sectorToX,
        int* fromYPtr, int* toYPtr,
        int* ceilingStartPtr, int* floorEndPtr,
        int width,
        int textureWidth,
        float yTextureIncr)
        where TWrap : struct, ITexelWrap
    {
        if (Sse.IsSupported)
        {
            Sse.Prefetch2(texturePtr);
        }

        const float oneOverTwoPi = 1f / (2 * MathF.PI);
        float textureWidth4 = textureWidth * repeatCount * oneOverTwoPi;

        Vector<float> textureWidth4V = Vector.Create(textureWidth4);
        Vector<float> yTextureIncrV = Vector.Create(yTextureIncr);
        Vector<float> viewAngleV = Vector.Create(viewAngle);
        uint prepared = TWrap.Prepare(textureWidth);
        Vector<int> preparedV = Vector.Create((int)prepared);

        for (int x = sectorFromX; x <= sectorToX;)
        {
            ushort count = repeatedCount[x - sectorFromX];

            if (count == 0)
            {
                x++;
                continue;
            }

            if (count >= Vector<int>.Count)
            {
                Vector<int> wallStartY = Vector.Load(fromYPtr + x);
                Vector<int> wallEndY = Vector.Load(toYPtr + x);

                Vector<int> ceilingStartY = Vector.Load(ceilingStartPtr + x);
                Vector<int> floorEndY = Vector.Load(floorEndPtr + x);

                wallStartY = Vector.ClampNative(wallStartY, ceilingStartY, floorEndY);
                wallEndY = Vector.ClampNative(wallEndY, ceilingStartY, floorEndY);

                (int min_t, int max_t, int min_b, int max_b) = LaneRows.CalculateTopBottoms(wallStartY, wallEndY);

                if (min_b > max_t)
                {
                    RenderLine(x, wallEndY, wallStartY, min_t, max_t, min_b, max_b);
                }
                else
                {
                    for (int i = 0; i < Vector<int>.Count; i++)
                    {
                        RenderColumn(wallStartY[i], wallEndY[i], x + i);
                    }
                }

                x += Vector<int>.Count;

                continue;
            }

            while (count-- > 0)
            {
                int wallStartY = fromYPtr[x];
                int wallEndY = toYPtr[x];

                int ceilingStartY = ceilingStartPtr[x];
                int floorEndY = floorEndPtr[x];

                wallStartY = Math.Clamp(wallStartY, ceilingStartY, floorEndY);
                wallEndY = Math.Clamp(wallEndY, ceilingStartY, floorEndY);


                RenderColumn(wallStartY, wallEndY, x);

                x++;
            }
        }

        return;


        void RenderLine(
            int x,
            Vector<int> to, Vector<int> from,
            int min_t, int max_t, int min_b, int max_b
            )
        {
            Vector<float> angleXV = MathFormulas.ClampAngle(Vector.Load(angleCachePtr + x) - viewAngleV);

            Vector<float> vScreenV = max_t * yTextureIncrV;
            Vector<int> texXV = Vector.ConvertToInt32Native(textureWidth4V * angleXV);

            // one wrap per group of columns; the angle is not negative
            texXV = TWrap.Wrap(texXV, preparedV, prepared);

            // render tops where there is no shared window
            if (min_t != max_t)
            {
                RenderColumnAngleTop(min_t, max_t, from, texXV, x);
            }

            uint* fromPtr = screenPtr + max_t * width + x;

            for (int y = max_t; y < min_b; y++)
            {
                Vector<int> textureIndex = texXV + textureWidth * Vector.ConvertToInt32Native(vScreenV);
                Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);
                gathered.Store(fromPtr);

                fromPtr += width;
                vScreenV += yTextureIncrV;
            }

            // render bottoms where there is no shared window
            if (min_b != max_b)
            {
                RenderColumnAngleBottom(min_b, max_b, to, texXV, x);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RenderColumnAngleBottom(
            int min_b,
            int max_b,
            Vector<int> to,
            Vector<int> texXV,
            int xStart)
        {
            uint* screenTexPtr = screenPtr + min_b * width + xStart;

            float vScreen = min_b * yTextureIncr;

            for (int y = min_b; y < max_b; y++)
            {
                int yIndex = textureWidth * float.ConvertToIntegerNative<int>(vScreen);

                if (TWrap.DrawsMaskedRowsByLane)
                {
                    DrawSkyBottomLanes(screenTexPtr, texturePtr, in to, in texXV, yIndex, y);
                }
                else
                {
                    Vector<int> indexV = texXV + Vector.Create(yIndex);
                    Vector<uint> maskV = Vector.GreaterThan(to, Vector.Create(y)).As<int, uint>();

                    DrawSimplePixel.DrawLine(screenTexPtr, Vector.GatherMask(texturePtr, indexV, maskV), maskV);
                }

                screenTexPtr += width;
                vScreen += yTextureIncr;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RenderColumnAngleTop(
            int min_t,
            int max_t,
            Vector<int> from,
            Vector<int> texXV,
            int xStart)
        {
            uint* screenTexPtr = screenPtr + min_t * width + xStart;

            float vScreen = min_t * yTextureIncr;

            for (int y = min_t; y < max_t; y++)
            {
                int yIndex = textureWidth * float.ConvertToIntegerNative<int>(vScreen);

                if (TWrap.DrawsMaskedRowsByLane)
                {
                    DrawSkyTopLanes(screenTexPtr, texturePtr, in from, in texXV, yIndex, y);
                }
                else
                {
                    Vector<int> indexV = texXV + Vector.Create(yIndex);
                    Vector<uint> maskV = Vector.LessThanOrEqual(from, Vector.Create(y)).As<int, uint>();

                    DrawSimplePixel.DrawLine(screenTexPtr, Vector.GatherMask(texturePtr, indexV, maskV), maskV);
                }

                screenTexPtr += width;
                vScreen += yTextureIncr;
            }
        }

        void RenderColumn(int fromY, int toY, int x)
        {
            uint* fromPtr = screenPtr + fromY * width + x;
            uint* toPtr = screenPtr + toY * width + x;

            float angleX = *(angleCachePtr + x) - viewAngle;
            angleX = MathFormulas.ClampAngle(angleX);

            int texX = (int)TWrap.Wrap((uint)float.ConvertToIntegerNative<int>(textureWidth4 * angleX), prepared);

            float vScreen = fromY * yTextureIncr;
            uint* textureColumnPtr = texturePtr + texX;

            for (; fromPtr < toPtr; vScreen += yTextureIncr, fromPtr += width)
            {
                int index = textureWidth * float.ConvertToIntegerNative<int>(vScreen);
                uint tex = *(textureColumnPtr + index);
                *fromPtr = tex;
            }
        }
    }

    // kept out of line: inlined, the lane vectors are held in registers and reading a lane costs more
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawSkyBottomLanes(uint* screenPtr, uint* texturePtr, in Vector<int> to, in Vector<int> texXV, int yIndex, int y)
    {
        for (int i = 0; i < Vector<int>.Count; i++)
        {
            if (to[i] <= y)
            {
                continue;
            }

            screenPtr[i] = texturePtr[texXV[i] + yIndex];
        }
    }

    // kept out of line: inlined, the lane vectors are held in registers and reading a lane costs more
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawSkyTopLanes(uint* screenPtr, uint* texturePtr, in Vector<int> from, in Vector<int> texXV, int yIndex, int y)
    {
        for (int i = 0; i < Vector<int>.Count; i++)
        {
            if (from[i] > y)
            {
                continue;
            }

            screenPtr[i] = texturePtr[texXV[i] + yIndex];
        }
    }
}
