using System.Text;

namespace AuraEngine.DevStudio.Core;

/// <summary>Records a session's process output without making disk availability a prerequisite for draining it.</summary>
public sealed class SessionOutputRecorder(string directory, Action<string> display, Action<string, Exception> warn)
{
    public sealed record Failure(string Path, string Message);
    private sealed class SinkState
    {
        public long Bytes;
        public bool Failed;
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, SinkState> _sinks = new(StringComparer.Ordinal);
    private Failure? _firstFailure;
    private const int MaxLineChars = 16384;
    private const long MaxFileBytes = 4 * 1024 * 1024;

    // Unlike the bounded display queue, this stays visible even if later output floods it.
    public Failure? FirstFailure { get { lock (_gate) return _firstFailure; } }

    public void Record(string file, string text)
    {
        var line = text.Length > MaxLineChars ? text[..MaxLineChars] + "…" : text;
        lock (_gate)
        {
            if (!_sinks.TryGetValue(file, out var sink)) _sinks[file] = sink = new SinkState();
            if (!sink.Failed && sink.Bytes < MaxFileBytes)
            {
                var path = Path.Combine(directory, file);
                try
                {
                    File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
                    sink.Bytes += Encoding.UTF8.GetByteCount(line + Environment.NewLine);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // One failed file is disabled for this session; keep consuming both pipes.
                    sink.Failed = true;
                    _firstFailure ??= new(path, error.Message);
                    warn(path, error);
                }
            }
            display(line);
        }
    }
}
