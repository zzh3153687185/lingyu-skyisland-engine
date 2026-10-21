using System;
using System.IO;
using System.Threading;

namespace AuraEngine.Development;

/// <summary>Single-writer diagnostic publication, compatible with live delete-sharing readers.</summary>
public static class DevelopmentAtomicFile
{
    public static void WriteAllBytes(string path, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(bytes);
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(temporary, path, null, ignoreMetadataErrors: true);
                    else File.Move(temporary, path);
                    return;
                }
                catch (Exception exception) when (attempt < 2 && File.Exists(temporary) && IsSharingConflict(exception))
                {
                    // At most 6ms total on an occasional locked publication. Real
                    // permissions failures still reach PersistState and its error log.
                    Thread.Sleep(2 << attempt);
                }
            }
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool IsSharingConflict(Exception exception)
        => exception is IOException or UnauthorizedAccessException && (exception.HResult & 0xffff) is 5 or 32 or 33;
}
