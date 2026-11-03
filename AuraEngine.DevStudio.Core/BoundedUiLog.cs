namespace AuraEngine.DevStudio.Core;

/// <summary>A bounded, thread-safe display buffer. This does not control or replace disk logs.</summary>
public sealed class BoundedUiLog
{
    private readonly object _gate = new();
    private readonly Queue<string> _lines = new();
    private readonly int _capacity;
    private readonly int _maxLineLength;
    private long _dropped;

    public BoundedUiLog(int capacity = 512, int maxLineLength = 2048)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (maxLineLength < 2) throw new ArgumentOutOfRangeException(nameof(maxLineLength));
        _capacity = capacity;
        _maxLineLength = maxLineLength;
    }

    public void Enqueue(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Length > _maxLineLength)
        {
            var count = _maxLineLength - 1;
            // Avoid leaving an unmatched UTF-16 surrogate at the truncation boundary.
            if (char.IsHighSurrogate(line[count - 1]) && char.IsLowSurrogate(line[count])) count--;
            line = line[..count] + "…";
        }
        lock (_gate)
        {
            if (_lines.Count == _capacity)
            {
                _lines.Dequeue();
                if (_dropped < long.MaxValue) _dropped++;
            }
            _lines.Enqueue(line);
        }
    }

    public UiLogBatch Drain(int maxLines)
    {
        if (maxLines <= 0) throw new ArgumentOutOfRangeException(nameof(maxLines));
        lock (_gate)
        {
            var count = Math.Min(maxLines, _lines.Count);
            var lines = new string[count];
            for (var i = 0; i < count; i++) lines[i] = _lines.Dequeue();
            var dropped = _dropped;
            _dropped = 0;
            return new UiLogBatch(lines, dropped);
        }
    }
}

public sealed record UiLogBatch(IReadOnlyList<string> Lines, long DroppedCount);
