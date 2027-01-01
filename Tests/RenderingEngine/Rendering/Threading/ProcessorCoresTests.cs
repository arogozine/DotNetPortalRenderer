using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Threading;
using RenderingEngine.Simulation;
using RenderingEngine.Snapshot;
using System.Globalization;

namespace Tests.RenderingEngine.Rendering.Threading;

// AI Assisted
/// <summary>skips where there are no two cores that run two threads each, or where a thread's cores cannot be read</summary>
public sealed class SkipIfThreadsCannotBePinnedFactAttribute : FactAttribute
{
    public SkipIfThreadsCannotBePinnedFactAttribute()
    {
        Skip = OperatingSystem.IsLinux() && ProcessorCores.WithSiblings().Length >= 2 ?
            null : "Needs Linux and two cores that each run two threads.";
    }
}

/// <summary>
/// which cores the render threads are kept on. Threads that are pinned here are made by the test and end with it.
/// AI Assisted
/// </summary>
public unsafe class ProcessorCoresTests
{
    private const int Width = 320;
    private const int Height = 200;

    public static TheoryData<ulong[], ulong, ulong[]> Topologies => new()
    {
        // two cores of two threads, listed once for each logical processor
        { [0b0101, 0b1010, 0b0101, 0b1010], 0b1111, [0b0101, 0b1010] },
        // two threaded cores next to two that run one thread
        { [0b0000_0011, 0b0000_1100, 0b0001_0000, 0b0010_0000], 0b0011_1111, [0b0011, 0b1100] },
        // one thread on every core
        { [1, 2, 4, 8], 0b1111, [] },
        // the process may only use one thread of each core
        { [0b0101, 0b1010], 0b0011, [] },
        // the process may use one core
        { [0b0101, 0b1010], 0b1010, [0b1010] },
    };

    [Theory]
    [MemberData(nameof(Topologies))]
    public void WithSiblings_KeepsTheCoresWithTwoThreadsTheProcessMayUse(ulong[] cores, ulong allowed, ulong[] expected)
    {
        Assert.Equal(expected, ProcessorCores.WithSiblings(cores, allowed));
    }

    [SkipIfThreadsCannotBePinnedFact]
    public void RenderWorker_WithProcessors_RunsOnThem()
    {
        ulong core = ProcessorCores.WithSiblings()[1];
        ulong seen = 0;

        using var worker = new RenderWorker(() => seen = AllowedProcessors(), core);
        worker.Start();
        worker.Wait();
        worker.ThrowIfFailed();

        Assert.Equal(core, seen);
    }

    [SkipIfThreadsCannotBePinnedFact]
    public void DrawFrame_PinningThreads_KeepsTheCallingThreadOnTheFirstCore_AndDrawsTheSameFrame()
    {
        MapData map = ParallelRenderTests.CreateHallWithTwoRooms();
        FrameSnapshot snapshot = Snapshot(map);

        (ulong after, uint[] unpinned) = DrawOnNewThread(map, snapshot, pinThreads: false);
        (ulong pinned, uint[] frame) = DrawOnNewThread(map, snapshot, pinThreads: true);

        Assert.Equal(AllowedProcessors(), after);
        Assert.Equal(ProcessorCores.WithSiblings()[0], pinned);
        Assert.Equal(unpinned, frame);
    }

    // the frame, and what the thread that drew it was allowed to run on afterwards
    private static (ulong Processors, uint[] Frame) DrawOnNewThread(MapData map, FrameSnapshot snapshot, bool pinThreads)
    {
        (ulong, uint[]) result = default;

        var thread = new Thread(() =>
        {
            using var renderer = new StripRenderer(GameResourceType.Doom, map, new TextureStore(), Width, Height, pinThreads: pinThreads);
            new Span<uint>(renderer.Buffer, Width * Height).Clear();
            uint[] frame = new ReadOnlySpan<uint>(renderer.DrawFrame(snapshot), Width * Height).ToArray();

            result = (AllowedProcessors(), frame);
        });

        thread.Start();
        thread.Join();

        return result;
    }

    private static FrameSnapshot Snapshot(MapData map)
    {
        var world = new WorldState(map);
        var snapshot = new FrameSnapshot { Eye = new Eye { Sector = 0, X = 64f, Y = 128f, Z = 41f, Sin = 0f, Cos = 1f } };
        snapshot.CopyStates(world.Sectors, world.Sprites);

        return snapshot;
    }

    // of the calling thread, from a list such as "0,2" or "0-3"
    private static ulong AllowedProcessors()
    {
        const string Name = "Cpus_allowed_list:";
        string list = File.ReadLines("/proc/thread-self/status").First(static line => line.StartsWith(Name, StringComparison.Ordinal));
        ulong processors = 0;

        foreach (string range in list[Name.Length..].Trim().Split(','))
        {
            int[] ends = [.. range.Split('-').Select(static end => int.Parse(end, CultureInfo.InvariantCulture))];

            for (int cpu = ends[0]; cpu <= ends[^1]; cpu++)
            {
                processors |= 1UL << cpu;
            }
        }

        return processors;
    }
}
