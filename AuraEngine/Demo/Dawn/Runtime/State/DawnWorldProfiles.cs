using System;
using System.Collections.Generic;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Dawn journey isolation only; ordinary engine profiles are never migrated.</summary>
public static class DawnWorldProfiles
{
    public static string DirectoryFor(DawnPlaythroughState state, bool developer)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.RunKind != (developer ? "developer" : "normal"))
            throw new InvalidDataException("Dawn run kind does not match the requested profile mode.");
        if (state.SaveId is not { Length: 32 } || !Guid.TryParseExact(state.SaveId, "N", out Guid id))
            throw new InvalidDataException("Dawn SaveId must be a 32-digit hexadecimal GUID without path syntax.");
        return (developer ? "dawn-developer-" : "dawn-player-") + id.ToString("N");
    }

    /// <summary>Archives only the named main save and its backup, with one shared unique suffix.</summary>
    public static IReadOnlyList<string> ArchivePrevious(string savePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(savePath);
        string main = Path.GetFullPath(savePath);
        string suffix = ".previous-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffff") + "-" + Guid.NewGuid().ToString("N");
        List<(string Source, string Archive)> moved = [];
        try
        {
            foreach (string source in new[] { main, main + ".bak" })
            {
                if (!File.Exists(source)) continue;
                string archive = source + suffix;
                File.Move(source, archive, overwrite: false);
                moved.Add((source, archive));
            }
        }
        catch (Exception failure)
        {
            // Two renames are not crash-atomic. On a normal I/O failure, restore any
            // completed rename without overwriting a concurrently created save.
            List<Exception> failures = [failure];
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                try { File.Move(moved[i].Archive, moved[i].Source, overwrite: false); }
                catch (Exception rollbackFailure) { failures.Add(rollbackFailure); }
            }
            if (failures.Count > 1) throw new AggregateException("Dawn archive rollback failed; preserve the named archive files.", failures);
            throw;
        }
        return moved.ConvertAll(pair => pair.Archive).AsReadOnly();
    }
}
