using RenderingEngine.Snapshot;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Simulation;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Tests.RenderingEngine.Rendering;

namespace Tests.RenderingEngine;

// AI Assisted
public unsafe class GameRenderingThreadTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(100);

    private sealed class FakeRenderer : IFrameRenderer
    {
        public Func<FrameSnapshot, bool> OnDraw { get; init; } = static _ => true;
        public ManualResetEventSlim Disposed { get; } = new();
        public void* Buffer => (void*)1;

        public void* DrawFrame(FrameSnapshot snapshot)
        {
            _ = OnDraw(snapshot);
            return Buffer;
        }

        public void Dispose() => Disposed.Set();
    }

    private static GameSession Session() =>
        new(new LoadedGame(TestMaps.Room(512).WithSprites(TestSprites.Basic(default)), GameResourceType.Doom, new AssetStore()));

    private static GameRenderingThread Start(FakeRenderer renderer, GameSession? session = null,
        TimeSpan? frameTimeout = null, TimeSpan? stopTimeout = null)
    {
        var thread = new GameRenderingThread((_, _) => renderer, session ?? Session(), frameTimeout ?? Long, stopTimeout ?? Long);
        thread.StartTheGameLoop(1, 1);
        return thread;
    }

    [Fact]
    public void RequestNextFrame_CallerChangesSnapshotAfterwards_RendererSeesTheRequestedValues()
    {
        using var release = new ManualResetEventSlim();
        float seen = 0f;
        var renderer = new FakeRenderer
        {
            OnDraw = p =>
            {
                _ = release.Wait(Long);
                seen = p.Eye.X;
                return true;
            }
        };
        GameSession session = Session();
        session.Player.Where = (1f, 0f, 0f);

        using GameRenderingThread thread = Start(renderer, session);
        session.Player.Where = (2f, 0f, 0f);
        release.Set();

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(1f, seen);
    }

    [Fact]
    public void RequestNextFrame_WorldChangesAfterwards_ShowsInTheNextFrameOnly()
    {
        using var release = new ManualResetEventSlim();
        List<(float Floor, float Height, int Sprites)> seen = [];
        var renderer = new FakeRenderer
        {
            OnDraw = frame =>
            {
                _ = release.Wait(Long);
                seen.Add((frame.Sectors[0].Floor, frame.Sprites[0].Height, frame.SpriteCount));
                return true;
            }
        };
        GameSession session = Session();
        WorldState world = session.World;

        using GameRenderingThread thread = Start(renderer, session);
        world.SetSector(0, world.Sector(0) with { Floor = 24f });
        world.SetSprite(0, world.Sprites[0] with { Height = 8f });
        _ = world.Spawn(world.Sprites[0]);
        release.Set();

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        thread.RequestNextFrame();
        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal([(0f, 0f, 1), (24f, 8f, 2)], seen);
    }

    [Fact]
    public void RequestNextFrame_RepeatedLockStepFrames_RendererSeesEverySnapshotInOrder()
    {
        const int frames = 500;
        var seen = new List<float>();
        var renderer = new FakeRenderer { OnDraw = p => { seen.Add(p.Eye.X); return true; } };
        GameSession session = Session();
        using GameRenderingThread thread = Start(renderer, session);

        for (int i = 1; i <= frames; i++)
        {
            Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());

            session.Player.Where = (i, 0f, 0f);
            thread.RequestNextFrame();
        }

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(Enumerable.Range(0, frames + 1).Select(static i => (float)i), seen);
    }

    [Fact]
    public void StopTheGameLoop_FrameRequestedAndNeverWaitedFor_StopsAndDisposesRenderer()
    {
        for (int i = 0; i < 200; i++)
        {
            var renderer = new FakeRenderer();
            using GameRenderingThread thread = Start(renderer);

            Assert.True(thread.StopTheGameLoop());
            Assert.True(renderer.Disposed.IsSet);
        }
    }

    [Fact]
    public void WaitForRenderedFrame_AfterStop_KeepsReturningZero()
    {
        using GameRenderingThread thread = Start(new FakeRenderer());
        Assert.True(thread.StopTheGameLoop());

        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
    }

    [Fact]
    public void WaitForRenderedFrame_OneFrameFails_KeepsRendering()
    {
        int draws = 0;
        var renderer = new FakeRenderer { OnDraw = _ => ++draws == 1 ? throw new InvalidOperationException("boom") : true };
        using GameRenderingThread thread = Start(renderer);

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());

        thread.RequestNextFrame();

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(2, draws);
    }

    [Fact]
    public void WaitForRenderedFrame_EveryFrameFails_ReturnsZeroAndDisposesRenderer()
    {
        var renderer = new FakeRenderer { OnDraw = static _ => throw new InvalidOperationException("boom") };
        using GameRenderingThread thread = Start(renderer);

        for (int i = 1; i < GameRenderingThread.MaxConsecutiveFailures; i++)
        {
            _ = thread.WaitForRenderedFrame();
            thread.RequestNextFrame();
        }

        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
        Assert.True(renderer.Disposed.Wait(Long));
        Assert.True(thread.StopTheGameLoop());
    }

    [Fact]
    public void StopTheGameLoop_FrameInProgress_WaitsForItThenDisposesRenderer()
    {
        using var drawing = new ManualResetEventSlim();
        bool finished = false;
        var renderer = new FakeRenderer
        {
            OnDraw = _ =>
            {
                drawing.Set();
                Thread.Sleep(Short);
                return finished = true;
            }
        };
        using GameRenderingThread thread = Start(renderer);
        Assert.True(drawing.Wait(Long));

        Assert.True(thread.StopTheGameLoop());

        Assert.True(finished);
        Assert.True(renderer.Disposed.IsSet);
        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
    }

    [Fact]
    public void StopTheGameLoop_HungRenderer_GivesUpWithoutDisposingIt()
    {
        using var release = new ManualResetEventSlim();
        var renderer = new FakeRenderer { OnDraw = _ => release.Wait(Long) };
        GameRenderingThread thread = Start(renderer, frameTimeout: Short, stopTimeout: Short);

        Assert.Equal(nint.Zero, thread.WaitForRenderedFrame());
        Assert.False(thread.StopTheGameLoop());
        Assert.False(renderer.Disposed.IsSet);

        release.Set();

        Assert.True(renderer.Disposed.Wait(Long));
        thread.Dispose();
    }
}
