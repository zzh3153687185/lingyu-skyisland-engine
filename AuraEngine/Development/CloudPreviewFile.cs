using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace AuraEngine.Development;

internal sealed class CloudPreviewOutcomeUnknownException(Exception inner)
    : Exception("Cloud preview may have changed; inspect the running scene before trying again.", inner) { }

// Shared by the game and Studio. Only this fixed asset and an opaque 32-hex ID are accepted.
internal static class CloudPreviewFile
{
    internal const string Asset = "Demo/Dawn/Art/cloudsea-overhead-v2.png";
    internal const int MaxBytes = 8 * 1024 * 1024;
    internal const int MaxDimension = 4096;
    internal const int MaxPixels = 4 * 1024 * 1024;
    private static readonly byte[] Signature = [137,80,78,71,13,10,26,10];

    internal static void ValidateProcess(JsonElement metadata, int? expectedProcessId)
    {
        if (expectedProcessId is null || metadata.ValueKind != JsonValueKind.Object ||
            !metadata.TryGetProperty("processId", out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var actual) || actual != expectedProcessId)
            throw new InvalidDataException("Cloud preview session process does not match.");
    }

    internal static void EnsureReady(bool enabled, string version, string status, bool navigation, bool sceneChange, bool activeDawnWorld)
    {
        if (!enabled || version != "dawn" || status != "running" || navigation || sceneChange || !activeDawnWorld)
            throw new InvalidOperationException("Cloud preview requires an active Dawn development world without navigation.");
    }

    // Once the GPU operation starts, even an error/failed receipt can follow a visible change.
    // Do not claim a rollback and do not retry automatically.
    internal static void ApplyAndAcknowledge(Action apply, Action acknowledge)
    {
        try { apply(); acknowledge(); }
        catch (Exception error) { throw new CloudPreviewOutcomeUnknownException(error); }
    }

    internal static string Stage(string sourceRoot, string session, string id)
    {
        ValidateId(id);
        var source = Path.Combine(Path.GetFullPath(sourceRoot), "AuraEngine", "Content", "Demo", "Dawn", "Art", "cloudsea-overhead-v2.png");
        RejectLinks(source);
        var bytes = ReadBounded(source);
        ValidatePng(bytes);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        RejectLinks(session);
        var directory = Path.Combine(Path.GetFullPath(session), "cloud-preview");
        Directory.CreateDirectory(directory);
        RejectLinks(directory);
        var entryCount = 0;
        foreach (var _ in Directory.EnumerateFileSystemEntries(directory))
            if (++entryCount >= 32) throw new IOException("Preview session staging limit reached; start a new session.");
        var temporary = Path.Combine(directory, id + ".tmp");
        var target = Path.Combine(directory, id + ".png");
        var created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { created = true; file.Write(bytes); file.Flush(true); }
            File.Move(temporary, target, false);
        }
        catch
        {
            if (created && File.Exists(temporary)) File.Delete(temporary);
            throw;
        }
        return hash;
    }

    internal static byte[] ReadStaged(string session, string id, string expectedHash)
    {
        ValidateId(id);
        if (expectedHash is null || expectedHash.Length != 64 || !IsHex(expectedHash)) throw new InvalidDataException("Invalid preview hash.");
        var path = Path.Combine(Path.GetFullPath(session), "cloud-preview", id + ".png");
        RejectLinks(path);
        var bytes = ReadBounded(path);
        ValidatePng(bytes);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Preview changed after staging.");
        return bytes;
    }

    internal static void ValidatePng(byte[] bytes)
    {
        if (bytes.Length < 33 || bytes.Length > MaxBytes || !bytes.AsSpan(0, 8).SequenceEqual(Signature) ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(8, 4)) != 13 ||
            !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8)) throw new InvalidDataException("Invalid or oversized PNG header.");
        var width = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20, 4));
        if (width == 0 || height == 0 || width > MaxDimension || height > MaxDimension || (ulong)width * height > MaxPixels)
            throw new InvalidDataException("Preview dimensions exceed the limit.");
    }

    private static byte[] ReadBounded(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length < 33 || file.Length > MaxBytes) throw new InvalidDataException("Invalid preview length.");
        var bytes = new byte[checked((int)file.Length)];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new IOException("Preview changed while reading.");
        return bytes;
    }

    private static void ValidateId(string id)
    {
        if (id is null || id.Length != 32 || !IsHex(id)) throw new InvalidDataException("Invalid preview ID.");
    }
    private static bool IsHex(string text)
    {
        foreach (var c in text) if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }
    // Reject all existing reparse points, including ancestors. This is not a defense
    // against an adversarial process replacing an ancestor between check and open.
    private static void RejectLinks(string path)
    {
        var current = Path.GetFullPath(path);
        while (current is not null)
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("Preview paths cannot contain links.");
            current = Path.GetDirectoryName(current);
        }
    }
}
