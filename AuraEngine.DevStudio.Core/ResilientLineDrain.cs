namespace AuraEngine.DevStudio.Core;

/// <summary>
/// Research primitive: drains a single bounded line stream after a recoverable sink failure.
/// Not connected to game or command processes; it does not manage process lifetime or timeouts.
/// </summary>
public static class ResilientLineDrain
{
    public sealed record Result(long LinesRead, long TruncatedLines, Exception? SinkFailure);

    public static async Task<Result> DrainAsync(TextReader reader, int maxLineChars,
        Action<string, bool> sink, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(sink);
        long lines = 0, truncated = 0;
        Exception? sinkFailure = null;
        await BoundedLineReader.DrainAsync(reader, maxLineChars, (line, wasTruncated) =>
        {
            lines++;
            if (wasTruncated) truncated++;
            if (sinkFailure is not null) return;
            try { sink(line, wasTruncated); }
            catch (Exception error) when (error is not OutOfMemoryException and not OperationCanceledException)
            {
                // No further sink calls. Continue consuming so this failure alone cannot fill the pipe.
                sinkFailure = error;
            }
        }, cancellationToken).ConfigureAwait(false);
        return new Result(lines, truncated, sinkFailure);
    }
}