using System.Runtime.ExceptionServices;

namespace RenderingEngine.Rendering.Threading;

// AI Assisted
// runs one delegate on a dedicated thread, one call at a time. The thread starts on first use.
// Failures are captured on the worker and rethrown on the thread that waits for it.
internal sealed class RenderWorker : IDisposable
{
    private readonly Action _work;
    private readonly ulong _processors;
    private readonly SemaphoreSlim _workAvailable = new(0, 1);
    private readonly SemaphoreSlim _workDone = new(0, 1);
    private Thread? _thread;
    private ExceptionDispatchInfo? _failure;
    private volatile bool _stopped;
    private bool _disposed;

    /// <param name="processors">a mask of the logical processors the thread stays on, 0 to leave that to the system</param>
    public RenderWorker(Action work, ulong processors = 0)
    {
        _work = work;
        _processors = processors;
    }

    [MemberNotNull(nameof(_thread))]
    public void Start()
    {
        if (_thread is null)
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "Render Strip" };
            _thread.Start();
        }

        _failure = null;
        _ = _workAvailable.Release();
    }

    /// <summary>
    /// Blocks until the started work has finished. Safe to call from a finally block.
    /// </summary>
    public void Wait()
    {
        _workDone.Wait();
    }

    /// <summary>
    /// Rethrows a failure from the work that was waited for. Call only after <see cref="Wait"/>.
    /// </summary>
    public void ThrowIfFailed()
    {
        _failure?.Throw();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_thread is not null)
        {
            _stopped = true;
            _ = _workAvailable.Release();
            _thread.Join();
        }

        _workAvailable.Dispose();
        _workDone.Dispose();
    }

    private void Loop()
    {
        if (_processors != 0)
        {
            _ = ProcessorCores.TryPinCurrentThread(_processors);
        }

        while (true)
        {
            _workAvailable.Wait();

            if (_stopped)
            {
                return;
            }

            try
            {
                _work();
            }
            catch (Exception ex)
            {
                _failure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                _ = _workDone.Release();
            }
        }
    }
}
