using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace FrameTrace.Persistence;

/// <summary>
/// Minimal structured file logger: one line per entry with timestamp, level, category and message.
/// Files rotate daily or when they exceed <c>maxBytes</c>; only the newest <c>maxFiles</c> files are kept.
/// </summary>
public sealed class RotatingFileLoggerProvider : ILoggerProvider
{
    private readonly object _lock = new();
    private readonly string _directory;
    private readonly long _maxBytes;
    private readonly int _maxFiles;
    private StreamWriter? _writer;
    private string? _currentPath;
    private DateOnly _currentDate;
    private int _rotationIndex;

    public string LogDirectory => _directory;

    public RotatingFileLoggerProvider(string? logDirectory = null, long maxBytes = 2 * 1024 * 1024, int maxFiles = 5)
    {
        _directory = string.IsNullOrWhiteSpace(logDirectory) ? Path.Combine(JsonSettingsStore.DefaultDataDirectory, "logs") : logDirectory!;
        _maxBytes = Math.Max(64 * 1024, maxBytes);
        _maxFiles = Math.Max(1, maxFiles);
        Directory.CreateDirectory(_directory);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    internal void Write(string level, string category, string message, Exception? exception)
    {
        lock (_lock)
        {
            try
            {
                EnsureWriter();
                if (_writer == null) return;
                var sb = new StringBuilder();
                sb.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                sb.Append(" [").Append(level).Append("] ");
                sb.Append(category).Append(": ").Append(message);
                if (exception != null) sb.Append(" | ").Append(exception.GetType().Name).Append(": ").Append(exception.Message);
                _writer.WriteLine(sb.ToString());
                _writer.Flush();
            }
            catch
            {
                // logging must never crash the application
            }
        }
    }

    private void EnsureWriter()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        bool needNew = _writer == null || _currentPath == null || today != _currentDate;
        if (!needNew && _writer != null && _writer.BaseStream.Length >= _maxBytes) needNew = true;
        if (!needNew) return;

        _writer?.Dispose();
        _writer = null;
        if (today != _currentDate)
        {
            _currentDate = today;
            _rotationIndex = 0;
        }
        else
        {
            _rotationIndex++;
        }
        string name = _rotationIndex == 0
            ? $"frametrace-{today:yyyyMMdd}.log"
            : $"frametrace-{today:yyyyMMdd}-{_rotationIndex}.log";
        _currentPath = Path.Combine(_directory, name);
        _writer = new StreamWriter(new FileStream(_currentPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
        PruneOldFiles();
    }

    private void PruneOldFiles()
    {
        try
        {
            var files = new DirectoryInfo(_directory).GetFiles("frametrace-*.log").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
            for (int i = _maxFiles; i < files.Count; i++)
            {
                try { files[i].Delete(); } catch { /* ignore */ }
            }
        }
        catch { /* ignore */ }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            try { _writer?.Dispose(); } catch { /* ignore */ }
            _writer = null;
        }
    }

    private sealed class FileLogger : ILogger
    {
        private readonly RotatingFileLoggerProvider _provider;
        private readonly string _category;

        public FileLogger(RotatingFileLoggerProvider provider, string category)
        {
            _provider = provider;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            string level = logLevel switch
            {
                LogLevel.Trace => "TRC",
                LogLevel.Debug => "DBG",
                LogLevel.Information => "INF",
                LogLevel.Warning => "WRN",
                LogLevel.Error => "ERR",
                LogLevel.Critical => "CRT",
                _ => "INF",
            };
            _provider.Write(level, _category, formatter(state, exception), exception);
        }
    }
}
