using Tooling;

namespace Tests;

// AI Assisted
// each test owns its logger and file, so disposing it flushes without closing AsyncLogger.Default
public sealed class AsyncLoggerTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"logger-test-{Guid.NewGuid()}.txt");
    private readonly AsyncLogger _logger;

    public AsyncLoggerTests()
    {
        _logger = new AsyncLogger(_path);
    }

    public void Dispose()
    {
        _logger.Dispose();
        File.Delete(_path);
    }

    private string DisposeAndReadLogFile()
    {
        _logger.Dispose();
        return File.ReadAllText(_path);
    }

    [Fact]
    public void AddLog_ForEachSeverity_WritesEverySeverity()
    {
        foreach (LogSeverity severity in Enum.GetValues<LogSeverity>())
        {
            _logger.AddLog(severity, $"severity test {severity}");
        }

        string contents = DisposeAndReadLogFile();

        foreach (LogSeverity severity in Enum.GetValues<LogSeverity>())
        {
            Assert.Contains($"{severity} - severity test {severity}.", contents);
        }
    }

    [Fact]
    public void Dispose_WithManyQueuedEntries_WritesAllOfThemInOrder()
    {
        const int count = 2_000;

        for (int i = 0; i < count; i++)
        {
            _logger.AddLog(LogSeverity.Info, $"entry-{i}");
        }

        _logger.Dispose();
        string[] lines = File.ReadAllLines(_path);

        Assert.Equal(count, lines.Length);
        for (int i = 0; i < count; i++)
        {
            Assert.EndsWith($"entry-{i}.", lines[i]);
        }
    }

    [Fact]
    public void AddLog_WithExceptionHavingInnerExceptionChain_WritesAllMessages()
    {
        var innerMost = new InvalidOperationException("innermost-message");
        var middle = new InvalidOperationException("middle-message", innerMost);
        var outer = new InvalidOperationException("outer-message", middle);

        _logger.AddLog(LogSeverity.Error, "failure", outer);
        string contents = DisposeAndReadLogFile();

        Assert.Contains("outer-message", contents);
        Assert.Contains("middle-message", contents);
        Assert.Contains("innermost-message", contents);
    }

    [Fact]
    public void AddLog_ConcurrentCallsFromMultipleThreads_WritesAllEntries()
    {
        const int count = 1_000;

        _ = Parallel.For(0, count, i => _logger.AddLog(LogSeverity.Debug, $"concurrent-{i}"));
        string contents = DisposeAndReadLogFile();

        for (int i = 0; i < count; i++)
        {
            Assert.Contains($"concurrent-{i}.", contents);
        }
    }

    [Fact]
    public void AddLog_AfterDispose_IsIgnored()
    {
        _logger.AddLog(LogSeverity.Info, "before");
        _logger.Dispose();

        _logger.AddLog(LogSeverity.Info, "after");
        _logger.Dispose();

        string contents = File.ReadAllText(_path);
        Assert.Contains("before.", contents);
        Assert.DoesNotContain("after.", contents);
    }

    [Fact]
    public void Constructor_WithoutPath_IgnoresLogs()
    {
        using var logger = new AsyncLogger(null);

        logger.AddLog(LogSeverity.Info, "dropped");
    }
}
