using System.Text.Json;

namespace AuraEngine.DevStudio.Core;

/// <summary>Reads immutable versions published by the local runtime's atomic writer.</summary>
public static class SharedDiagnosticJson
{
    public static FileStream OpenRead(string path)
        => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public static JsonElement? Read(string path)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                using var stream = OpenRead(path);
                if (stream.Length > 512 * 1024) throw new InvalidDataException("Diagnostic payload is too large.");
                using var document = JsonDocument.Parse(stream);
                return document.RootElement.Clone();
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (JsonException) { return null; }
            catch (InvalidDataException) { throw; }
            catch (Exception exception) when (attempt < 2 && IsSharingConflict(exception))
            {
                Thread.Sleep(2 << attempt);
            }
            catch (IOException) { return null; }
            // Persistent UnauthorizedAccessException remains visible in Studio's
            // error panel. It must not masquerade as a session that has not started.
        }
    }

    private static bool IsSharingConflict(Exception exception)
        => exception is IOException or UnauthorizedAccessException && (exception.HResult & 0xffff) is 5 or 32 or 33;
}
