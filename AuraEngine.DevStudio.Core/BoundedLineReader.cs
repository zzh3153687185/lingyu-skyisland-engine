using System.Text;

namespace AuraEngine.DevStudio.Core;

/// <summary>Reads bounded lines while continuing to drain an oversized line. Not yet wired into process output.</summary>
public static class BoundedLineReader
{
    public static async Task DrainAsync(TextReader reader, int maxLineChars, Action<string, bool> onLine,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(onLine);
        if (maxLineChars < 2) throw new ArgumentOutOfRangeException(nameof(maxLineChars));
        var buffer = new char[4096];
        var line = new StringBuilder(Math.Min(maxLineChars, buffer.Length));
        var truncated = false;
        var skipLf = false;
        void Emit()
        {
            if (truncated && line.Length > 0 && char.IsHighSurrogate(line[^1])) line.Length--;
            onLine(line.ToString(), truncated);
            line.Clear();
            truncated = false;
        }
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (count == 0) break;
            for (var i = 0; i < count; i++)
            {
                var c = buffer[i];
                if (skipLf)
                {
                    skipLf = false;
                    if (c == '\n') continue;
                }
                if (c is '\r' or '\n')
                {
                    Emit();
                    skipLf = c == '\r';
                }
                else if (line.Length < maxLineChars) line.Append(c);
                else truncated = true;
            }
        }
        if (line.Length > 0 || truncated) Emit();
    }
}