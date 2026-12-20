using SoftwareRendererModels.RenderState;
using RenderingEngine;
using RenderingEngine.Rendering;

namespace Tests.RenderingEngine;

// AI Assisted
public unsafe class GameRenderingThreadTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(100);

    private sealed class FakeRenderer : IFrameRenderer
    {
        public Func<PlayerFrame, bool> OnDraw { get; init; } = static _ => true;
        public ManualResetEventSlim Disposed { get; } = new();
        public void* Buffer => (void*)1;

        public void* DrawFrame(PlayerFrame playerStateSnapshot)
        {
            _ = OnDraw(playerStateSnapshot);
            return Buffer;
        }

        public void Dispose() => Disposed.Set();
    }

    private static GameRenderingThread Start(FakeRenderer renderer, PlayerFrame? player = null,
        TimeSpan? frameTimeout = null, TimeSpan? stopTimeout = null)
    {
        var thread = new GameRenderingThread((_, _) => renderer, frameTimeout ?? Long, stopTimeout ?? Long);
        thread.StartTheGameLoop(1, 1, player ?? new PlayerFrame());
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
                seen = p.X;
                return true;
            }
        };
        var player = new PlayerFrame { X = 1f };

        using GameRenderingThread thread = Start(renderer, player);
        player.X = 2f;
        release.Set();

        Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());
        Assert.Equal(1f, seen);
    }

    [Fact]
    public void RequestNextFrame_RepeatedLockStepFrames_RendererSeesEverySnapshotInOrder()
    {
        const int frames = 500;
        var seen = new List<float>();
        var renderer = new FakeRenderer { OnDraw = p => { seen.Add(p.X); return true; } };
        var player = new PlayerFrame { X = 0f };
        using GameRenderingThread thread = Start(renderer, player);

        for (int i = 1; i <= frames; i++)
        {
            Assert.NotEqual(nint.Zero, thread.WaitForRenderedFrame());

            player.X = i;
            thread.RequestNextFrame(player);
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

        thread.RequestNextFrame(new PlayerFrame());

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
            thread.RequestNextFrame(new PlayerFrame());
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

    [Fact]
    public void CopyTo_EveryProperty_IsCopied()
    {
        var source = new PlayerFrame
        {
            Sector = 1, Angle = 2f, Sin = 3f, Cos = 4f, X = 5f, Y = 6f, Z = 7f,
            Velocity = (8f, 9f, 10f), Yaw = 11f, AnimationSeconds = 12f
        };
        var target = new PlayerFrame();

        source.CopyTo(target);

        Assert.All(typeof(PlayerFrame).GetProperties(),
            property => Assert.Equal(property.GetValue(source), property.GetValue(target)));
    }
}
