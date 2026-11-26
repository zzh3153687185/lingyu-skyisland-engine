namespace AuraEngine.DevStudio.Core;

/// <summary>
/// Research primitive: drains a single bounded line stream after a recoverable sink failure.
/// Not connected to game or command processes; it does not manage process lifetime or timeouts.
/// </summary>
public static class ResilientLineDrain
{
    public sealed record Result(long LinesRead, long TruncatedLines, Exception? SinkFailure);

    public sealed class ReadAfterSinkFailureException(Exception readFailure, Exception sinkFailure)
        : IOException("Reading failed after the output sink had already failed.", readFailure)
    {
        public Exception SinkFailure { get; } = sinkFailure;
    }

    public sealed class CanceledAfterSinkFailureException(OperationCanceledException cancellation, Exception sinkFailure)
        : OperationCanceledException("Reading was canceled after the output sink had already failed.", cancellation, cancellation.CancellationToken)
    {
        public Exception SinkFailure { get; } = sinkFailure;
    }

    public static async Task<Result> DrainAsync(TextReader reader, int maxLineChars,
        Action<string, bool> sink, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(sink);
        long lines = 0, truncated = 0;
        Exception? sinkFailure = null;
        try
        {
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
        }
        catch (OperationCanceledException error) when (sinkFailure is not null)
        {
            throw new CanceledAfterSinkFailureException(error, sinkFailure);
        }
        catch (Exception error) when (sinkFailure is not null && error is not OutOfMemoryException)
        {
            throw new ReadAfterSinkFailureException(error, sinkFailure);
        }
        return new Result(lines, truncated, sinkFailure);
    }
}
