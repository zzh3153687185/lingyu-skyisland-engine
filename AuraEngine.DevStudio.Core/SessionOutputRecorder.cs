using System.Text;

namespace AuraEngine.DevStudio.Core;

/// <summary>Records a session's process output without making disk availability a prerequisite for draining it.</summary>
public sealed class SessionOutputRecorder(string directory, Action<string> display, Action<string, Exception> warn,
    Action<string, string>? append = null)
{
    public sealed record Failure(string Path, string Message);
    public sealed record Failures(Failure? StandardOutput, Failure? StandardError);
    private sealed class SinkState
    {
        public long Bytes;
        public bool Failed;
    }

    private readonly object _gate = new();
    private readonly SinkState _stdout = new();
    private readonly SinkState _stderr = new();
    private Failures _failures = new(null, null);
    private const int MaxLineChars = 16384;
    private const long MaxFileBytes = 4 * 1024 * 1024;

    // Unlike the bounded display queue, this stays visible even if later output floods it.
    public Failures FailureState => Volatile.Read(ref _failures);

    public void Record(string file, string text)
    {
        var line = text.Length > MaxLineChars ? text[..MaxLineChars] + "…" : text;
        var sink = file switch
        {
            "stdout.log" => _stdout,
            "stderr.log" => _stderr,
            _ => throw new ArgumentException("Unknown session output stream.", nameof(file))
        };
        lock (_gate)
        {
            if (!sink.Failed && sink.Bytes < MaxFileBytes)
            {
                var path = Path.Combine(directory, file);
                try
                {
                    (append ?? AppendFile)(path, line + Environment.NewLine);
                    sink.Bytes += Encoding.UTF8.GetByteCount(line + Environment.NewLine);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // One failed file is disabled for this session; keep consuming both pipes.
                    sink.Failed = true;
                    var failure = new Failure(path, error.Message);
                    var snapshot = _failures;
                    Volatile.Write(ref _failures, file == "stdout.log"
                        ? snapshot with { StandardOutput = failure }
                        : snapshot with { StandardError = failure });
                    warn(path, error);
                }
            }
            display(line);
        }
    }

    private static void AppendFile(string path, string line) => File.AppendAllText(path, line, Encoding.UTF8);
}
