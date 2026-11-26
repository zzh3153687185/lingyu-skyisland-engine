using System.Security.Cryptography;
using System.Text;

namespace AuraEngine.DevStudio.Core;

public enum BuildInputStatus { Unknown, Matching, Changed }

public sealed record BuildProvenance(string Commit, string SourceFingerprint, DateTimeOffset BuiltAtUtc, bool DirtySource)
{
    public static BuildInputStatus CompareInputs(BuildProvenance? build, string? currentFingerprint)
    {
        if (string.IsNullOrWhiteSpace(build?.SourceFingerprint) || string.IsNullOrWhiteSpace(currentFingerprint))
            return BuildInputStatus.Unknown;
        return StringComparer.Ordinal.Equals(build.SourceFingerprint, currentFingerprint)
            ? BuildInputStatus.Matching : BuildInputStatus.Changed;
    }
    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    { ".git", ".dev-studio", ".dev-preview", "bin", "obj", "artifacts", ".vs" };
    private static readonly HashSet<string> InputExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".cs", ".csproj", ".sln", ".resx", ".xaml", ".json", ".csv", ".mgcb", ".png", ".wav", ".ogg", ".fx", ".comp", ".otf", ".spritefont", ".props", ".targets", ".ps1", ".cmd" };

    public static string Fingerprint(string root)
    {
        var files = new List<string>();
        var pending = new Stack<string>(); pending.Push(Path.GetFullPath(root));
        while (pending.TryPop(out var directory))
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) continue;
                if (Directory.Exists(entry))
                {
                    if (!IgnoredDirectories.Contains(Path.GetFileName(entry))) pending.Push(entry);
                }
                else if (InputExtensions.Contains(Path.GetExtension(entry))) files.Add(entry);
            }
        }
        files.Sort(StringComparer.Ordinal);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(root, file).Replace('\\', '/') + "\0"));
            using var input = File.OpenRead(file);
            hash.AppendData(SHA256.HashData(input));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
