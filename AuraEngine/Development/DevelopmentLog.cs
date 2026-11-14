using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace AuraEngine.Development;

/// <summary>Thread-safe JSONL output, rotated at 8 MiB with three previous files retained.</summary>
internal sealed class DevelopmentLog : IDisposable
{
    private const long RotationBytes = 8 * 1024 * 1024;
    private readonly object _gate = new();
    private readonly string _path;
    private readonly string _sessionId;
    private readonly TextWriter _originalOutput;
    private readonly TextWriter _originalError;
    private StreamWriter? _writer;
    private object? _fileStorageFailure;
    private bool _disposed;

    public DevelopmentLog(string directory, string sessionId)
    {
        _path = Path.Combine(directory, "logs.jsonl");
        _sessionId = sessionId;
        _originalOutput = Console.Out;
        _originalError = Console.Error;
        _writer = OpenWriter();
        Console.SetOut(new CaptureWriter(_originalOutput, this, "information", "console.stdout"));
        Console.SetError(new CaptureWriter(_originalError, this, "error", "console.stderr"));
    }

    private StreamWriter OpenWriter() => new(new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false)) { AutoFlush = true };

    public object? LastError { get; private set; }
    // Kept separately so a later application error cannot hide the loss of file logging.
    public object? FileStorageFailure => Volatile.Read(ref _fileStorageFailure);

    public void Write(string level, string category, string message, Exception? exception = null)
    {
        lock (_gate)
        {
            if (_disposed) return;
            StackFrame? source = null;
            if (exception is not null)
            {
                foreach (StackFrame frame in new StackTrace(exception, true).GetFrames())
                {
                    if (frame.GetFileName() is not null) { source = frame; break; }
                }
            }
            object entry = new
            {
                schemaVersion = 1,
                timestampUtc = DateTimeOffset.UtcNow,
                sessionId = _sessionId,
                processId = Environment.ProcessId,
                threadId = Environment.CurrentManagedThreadId,
                level,
                category,
                message,
                exception = exception?.ToString(),
                source = source is null ? null : new { file = source.GetFileName(), line = source.GetFileLineNumber(), method = source.GetMethod()?.ToString() }
            };
            if (level is "error" or "fatal") LastError = new
            {
                timestampUtc = DateTimeOffset.UtcNow, level, category,
                message = message.Length <= 2048 ? message : message[..2048],
                exceptionType = exception?.GetType().FullName,
                source = source is null ? null : new { file = source.GetFileName(), line = source.GetFileLineNumber(), method = source.GetMethod()?.ToString() }
            };
            if (_writer is null) return;
            try
            {
                if (_writer.BaseStream.Length >= RotationBytes)
                {
                    // Do not retain a disposed stream if rotation or reopening fails.
                    var previousWriter = _writer;
                    _writer = null;
                    previousWriter.Dispose();
                    for (int index = 3; index >= 1; index--)
                    {
                        string next = _path + "." + index;
                        string previous = index == 1 ? _path : _path + "." + (index - 1);
                        if (File.Exists(previous)) File.Move(previous, next, true);
                    }
                    _writer = OpenWriter();
                }
                // Exception.ToString is intentionally retained in full, including inner exceptions.
                _writer.WriteLine(JsonSerializer.Serialize(entry));
            }
            catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
            {
                DisableFileStorage(writeError, exception?.ToString() ?? message);
            }
        }
    }

    // Called under _gate. Never route this warning through the captured console.
    private void DisableFileStorage(Exception failure, string context)
    {
        var failedWriter = _writer;
        _writer = null;
        try { failedWriter?.Dispose(); }
        catch (Exception disposeError) when (disposeError is IOException or UnauthorizedAccessException) { }
        Volatile.Write(ref _fileStorageFailure, new { timestampUtc = DateTimeOffset.UtcNow, path = _path, error = failure.Message });
        try
        {
            _originalError.WriteLine("Development log file is unavailable; further file logging is disabled for this session.");
            _originalError.WriteLine(failure.ToString());
            _originalError.WriteLine(context);
        }
        catch (Exception reportError) when (reportError is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
    }

    public void Dispose()
    {
        // Flush before taking the log lock: a background console writer may hold its line lock.
        // The parent may have closed a redirected console pipe. This must not
        // prevent restoration of the original writers during shutdown.
        TryFlush(Console.Out);
        TryFlush(Console.Error);
        lock (_gate)
        {
            if (_disposed) return;
            Console.SetOut(_originalOutput);
            Console.SetError(_originalError);
            try { _writer?.Dispose(); }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException) { DisableFileStorage(failure, "Closing development log."); }
            finally { _writer = null; _disposed = true; }
        }
    }

    private static void TryFlush(TextWriter writer)
    {
        try { writer.Flush(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
    }

    private sealed class CaptureWriter(TextWriter target, DevelopmentLog log, string level, string category) : TextWriter
    {
        private readonly StringBuilder _line = new();
        private readonly object _lineGate = new();
        public override Encoding Encoding => target.Encoding;

        public override void Write(char value)
        {
            lock (_lineGate)
            {
                target.Write(value);
                if (value == '\r') return;
                if (value == '\n' || _line.Length >= 16 * 1024)
                {
                    if (_line.Length > 0) log.Write(level, category, _line.ToString());
                    _line.Clear();
                }
                else _line.Append(value);
            }
        }

        public override void Write(string? value)
        {
            if (value is null) return;
            foreach (char character in value) Write(character);
        }

        public override void Flush()
        {
            lock (_lineGate)
            {
                if (_line.Length > 0) log.Write(level, category, _line.ToString());
                _line.Clear();
                target.Flush();
            }
        }
    }
}
