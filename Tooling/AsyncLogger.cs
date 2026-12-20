using System.Text;
using System.Threading.Channels;

namespace Tooling;

public sealed class AsyncLogger : IDisposable
{
    public static readonly AsyncLogger Default = new();

    private readonly CancellationTokenSource _cancellationTokenSource;
    private int _disposed;

    private readonly StringBuilder _stringBuilder = new();
    private readonly Channel<string> _channel = Channel.CreateUnbounded<string>();

    private FileStream? _loggerStream;
    private Task? _loggerTask;

    private AsyncLogger() : this(GetDefaultLogPath())
    {
    }

    // AI Assisted: lets tests dispose a logger without closing Default
    internal AsyncLogger(string? filePath)
    {
        _cancellationTokenSource = new();
        _loggerStream = filePath is null ? null : OpenStream(filePath);
        InitializeTask();
    }

    private void InitializeTask()
    {
        if (_loggerStream is null)
        {
            return;
        }

        // AI Assisted: the loop gets its own copies, so Dispose can release the fields while it is still starting
        FileStream stream = _loggerStream;
        CancellationToken cancellationToken = _cancellationTokenSource.Token;
        _loggerTask = Task.Run(() => LoggingThread(stream, cancellationToken));
    }

    private async Task LoggingThread(FileStream stream, CancellationToken cancellationToken)
    {
        try
        {
            await using var writer = new StreamWriter(stream);
            writer.AutoFlush = true;

            // AI Assisted: ends once the channel is completed and drained
            await foreach (string logEntry in _channel.Reader.ReadAllAsync(cancellationToken))
            {
                Debug.WriteLine(logEntry);

                await writer.WriteLineAsync(logEntry.AsMemory(), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
            Debugger.Break();
        }
    }

    private readonly Lock _lock = new();

    public void AddLog(LogSeverity logSeverity, string message, Exception? ex = null)
    {
        lock (_lock)
        {
            if (_loggerStream is null)
            {
                return;
            }

            _ = _stringBuilder.Clear();
            _ = _stringBuilder
                .Append(DateTime.Now.ToString("HH:mm:ss"))
                .Append(": ")
                .Append(logSeverity.ToString())
                .Append(" - ")
                .Append(message)
                .Append('.');

            for (Exception? exp = ex; exp != null; exp = exp.InnerException)
            {
                _ = _stringBuilder
                    .AppendLine()
                    .Append(exp.Message)
                    .AppendLine()
                    .Append(exp.StackTrace);
            }

            _ = _channel.Writer.TryWrite(_stringBuilder.ToString());
        }
    }

    // AI Assisted
    private static string? GetDefaultLogPath()
    {
        const string LogName = "LOG.txt";

        string runDir = AppDomain.CurrentDomain.BaseDirectory;

        if (string.IsNullOrWhiteSpace(runDir) || !Directory.Exists(runDir))
        {
            Debug.WriteLine("Cannot determine the running directory.");
            return null;
        }

        return Path.Combine(runDir, LogName);
    }

    private static FileStream OpenStream(string filePath)
    {
        return new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, true);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        // AI Assisted: let the queued entries reach the file, and cancel only when that takes too long
        _ = _channel.Writer.TryComplete();

        try
        {
            if (_loggerTask?.Wait(TimeSpan.FromSeconds(2)) == false)
            {
                _cancellationTokenSource.Cancel();
                _ = _loggerTask.Wait(TimeSpan.FromSeconds(1));
            }
        }
        catch (AggregateException) { }

        lock (_lock)
        {
            _loggerStream?.Dispose();
            _loggerStream = null;
        }

        _cancellationTokenSource.Dispose();
    }
}
