using System.Text;
using System.Diagnostics;

namespace AuraEngine.DevStudio.Core;

/// <summary>Bounded command-output collection; a failed file sink does not stop either pipe from being read.</summary>
public sealed class StudioCommandOutput(string? logPath, Action<string> display, Action<string, string> logIssue)
{
    private const int MaxLineChars = 16 * 1024;
    private const int MaxResultChars = 1024 * 1024;
    private const long MaxLogBytes = 8 * 1024 * 1024;
    private readonly object _gate = new();
    private readonly StringBuilder _result = new();
    private bool _fileDisabled;
    private bool _lineWarningSent;
    private bool _resultTruncated;
    private string? _fileIssue;

    public string Result { get { lock (_gate) return _result.ToString(); } }
    public bool ResultTruncated { get { lock (_gate) return _resultTruncated; } }
    public string? FileIssue { get { lock (_gate) return _fileIssue; } }

    public string? DescribeNonzeroExit(int exitCode, string failureLabel, string truncatedWithLog, string truncatedWithoutLog)
    {
        if (exitCode == 0) return null;
        lock (_gate)
        {
            var truncatedLabel = logPath is not null && _fileIssue is null ? truncatedWithLog + " " + logPath : truncatedWithoutLog;
            return failureLabel + " " + exitCode + (_resultTruncated ? Environment.NewLine + truncatedLabel : "") + Environment.NewLine + _result;
        }
    }

    public Task DrainAsync(TextReader reader) => BoundedLineReader.DrainAsync(reader, MaxLineChars, HandleLine);

    // The caller owns process lifetime. This does not impose a timeout or terminate descendants.
    public async Task<int> ReadToCompletionAsync(Process process)
    {
        var stdout = Task.Run(() => DrainAsync(process.StandardOutput));
        var stderr = Task.Run(() => DrainAsync(process.StandardError));
        await Task.WhenAll(stdout, stderr, process.WaitForExitAsync()).ConfigureAwait(false);
        return process.ExitCode;
    }

    private void HandleLine(string line, bool truncated)
    {
        string displayLine = truncated ? line + "… [line truncated]" : line;
        lock (_gate)
        {
            if (truncated)
            {
                _resultTruncated = true;
                if (logPath is not null && !_lineWarningSent)
                {
                    _lineWarningSent = true;
                    _fileIssue ??= "单行输出过长，日志中该行已截断。";
                    logIssue(logPath, _fileIssue);
                }
            }
            var resultLine = displayLine + Environment.NewLine;
            int available = MaxResultChars - _result.Length;
            if (available > 0) _result.Append(resultLine.AsSpan(0, Math.Min(available, resultLine.Length)));
            if (resultLine.Length > available) _resultTruncated = true;

            if (logPath is not null && !_fileDisabled)
            {
                try
                {
                    if (new FileInfo(logPath).Length >= MaxLogBytes) throw new IOException("命令日志达到大小上限。");
                    File.AppendAllText(logPath, resultLine, Encoding.UTF8);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    _fileDisabled = true;
                    _fileIssue = error.Message;
                    logIssue(logPath, error.Message);
                }
            }
            display(displayLine);
        }
    }
}
