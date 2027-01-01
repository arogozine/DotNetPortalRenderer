using RenderingEngine;
using RenderingEngine.Snapshot;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.Map;
using System.Collections;
using System.Reflection;
using Tooling;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// the renderer is replaced on every resize, so it must release its memory and leave the textures to the caller
public unsafe class PortalRendererLifetimeTests
{
    private const int Width = 320;
    private const int Height = 200;

    private static readonly Eye Player = PlayerAt(64f, 128f);

    private static T Field<T>(object instance, string name)
    {
        for (Type? type = instance.GetType(); type is not null; type = type.BaseType)
        {
            FieldInfo? field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);

            if (field is not null)
            {
                return (T)field.GetValue(instance)!;
            }
        }

        throw new MissingFieldException(instance.GetType().Name, name);
    }

    private static int ImageCount(TextureStore store)
    {
        return Field<ICollection>(store, "_images").Count;
    }

    private static DoomRenderer CreateRenderer(TextureStore store, MapData? map = null)
    {
        return CreateDoomRenderer(Width, Height, map ?? ParallelRenderTests.CreateHallWithTwoRooms(), textures: store);
    }

    [Fact]
    public void Dispose_ReleasesEveryMemoryPool()
    {
        DoomRenderer renderer = CreateRenderer(new TextureStore());
        var screen = Field<ScreenMemory>(renderer, "_screen");
        AlignedMemoryPool[] pools =
        [
            Field<AlignedMemoryPool>(Field<ColumnBuffers>(renderer, "_columns"), "_pool"),
            Field<AlignedMemoryPool>(screen, "_bufferPool"),
            Field<AlignedMemoryPool>(screen, "_rowDistancePool"),
            Field<AlignedMemoryPool>(screen, "_columnAnglePool")
        ];
        var spriteCachePool = Field<DynamicAlignedMemoryPool>(renderer, "_spriteCachePool");
        _ = renderer.DrawFrame(Player);

        renderer.Dispose();

        Assert.All(pools, static pool => Assert.Equal(IntPtr.Zero, pool._ptr));
        Assert.All(spriteCachePool.Buckets, static ptr => Assert.Equal(IntPtr.Zero, ptr));
    }

    [Fact]
    public void Map_OnlyOneWithMirrorsGetsRoomForMirroredSectors()
    {
        MapData plain = TestMaps.TwoRooms();
        MapData mirrored = TestMaps.MirrorRoom();
        using DoomRenderer plainRenderer = CreateRenderer(new TextureStore(), plain);
        using DoomRenderer mirroredRenderer = CreateRenderer(new TextureStore(), mirrored);

        Assert.Equal(plain.Sectors.Length, Field<MirroredSectorTable>(plainRenderer, "_mirrors").Table.Length);
        Assert.Equal(mirrored.Sectors.Length + EngineConstants.MaxMirroredSectors,
            Field<MirroredSectorTable>(mirroredRenderer, "_mirrors").Table.Length);
    }

    [Fact]
    public void DrawFrame_WindowCacheHoldsTheOpenScreenAndOneSlotPerLayer()
    {
        using DoomRenderer renderer = CreateRenderer(new TextureStore(), TestMaps.TwoRooms());

        _ = renderer.DrawFrame(Player);

        Assert.Equal(2, renderer.LayerWalls.LayerCount);
        Assert.Equal(3 * Width, Field<DynamicAlignedMemoryPool>(renderer, "_spriteCachePool").GetBucketSize<int>());
    }

    [Fact]
    public void Dispose_WithBorrowedScreenMemory_LeavesItToItsOwner()
    {
        using var screen = new ScreenMemory(Width, Height);
        var renderer = new DoomRenderer(Width, Height, new TextureStore(), screen: screen)
        {
            Map = ParallelRenderTests.CreateHallWithTwoRooms()
        };
        _ = renderer.DrawFrame(Player);

        renderer.Dispose();

        Assert.NotEqual(IntPtr.Zero, Field<AlignedMemoryPool>(screen, "_bufferPool")._ptr);
    }

    // wall indices keep growing across maps, so each new map first touches a chunk of wall frames that does not exist yet.
    // Growing them lazily on the first frame once failed (NullReferenceException, lost state).
    [Fact]
    public void DrawFrame_ColdRendererOnNewSectors_DoesNotThrowAndRepeatsItsFirstFrame()
    {
        for (int i = 0; i < 200; i++)
        {
            using DoomRenderer renderer = CreateRenderer(new TextureStore());

            uint[] first = new ReadOnlySpan<uint>(renderer.DrawFrame(Player), Width * Height).ToArray();
            uint[] second = new ReadOnlySpan<uint>(renderer.DrawFrame(Player), Width * Height).ToArray();

            Assert.True(first.AsSpan().SequenceEqual(second), $"renderer {i}: the second frame differs from the first");
        }
    }

    // pixels that no wall or flat covers keep what the buffer held, so it has to start zeroed even on a recycled block
    [Fact]
    public void DrawFrame_ReplacementRenderer_RendersTheSameFrameAsTheOneItReplaced()
    {
        MapData map = ParallelRenderTests.CreateHallWithTwoRooms();
        var store = new TextureStore();

        for (int i = 0; i < 100; i++)
        {
            uint[] first;

            using (DoomRenderer renderer = CreateRenderer(store, map))
            {
                first = new ReadOnlySpan<uint>(renderer.DrawFrame(Player), Width * Height).ToArray();
                new Span<uint>(renderer.Buffer, Width * Height).Fill(uint.MaxValue);
            }

            using DoomRenderer replacement = CreateRenderer(store, map);
            uint[] second = new ReadOnlySpan<uint>(replacement.DrawFrame(Player), Width * Height).ToArray();

            Assert.True(first.AsSpan().SequenceEqual(second), $"replacement {i}: the frame differs");
        }
    }

    [Fact]
    public void Dispose_Twice_DoesNotThrow()
    {
        DoomRenderer renderer = CreateRenderer(new TextureStore());

        renderer.Dispose();
        renderer.Dispose();
    }

    [Fact]
    public void DrawFrame_UsesTheTextureStoreItWasGiven()
    {
        var store = new TextureStore();
        using DoomRenderer renderer = CreateRenderer(store);

        _ = renderer.DrawFrame(Player);

        Assert.True(ImageCount(store) > 0);
    }

    [Fact]
    public void NewRendererWithSameStore_ReusesTexturesAndRendersTheSameFrame()
    {
        var store = new TextureStore();
        MapData map = ParallelRenderTests.CreateHallWithTwoRooms();
        uint[] first;
        int imagesAfterFirst;

        using (DoomRenderer renderer = CreateRenderer(store, map))
        {
            first = new ReadOnlySpan<uint>(renderer.DrawFrame(Player), Width * Height).ToArray();
            imagesAfterFirst = ImageCount(store);
        }

        using DoomRenderer replacement = CreateRenderer(store, map);
        uint[] second = new ReadOnlySpan<uint>(replacement.DrawFrame(Player), Width * Height).ToArray();

        Assert.Equal(first, second);
        Assert.Equal(imagesAfterFirst, ImageCount(store));
    }
}
