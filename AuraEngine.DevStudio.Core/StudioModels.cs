using System.Text.Json;

namespace AuraEngine.DevStudio.Core;

public sealed record StudioNode(string Id, string Title);
public sealed record StudioVersion
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? SourceDirectory { get; init; }
    public string? GitRef { get; init; }
    public bool DevelopmentProtocol { get; init; } = true;
    public string[] Arguments { get; init; } = [];
    public StudioNode[] Nodes { get; init; } = [];
}

public sealed record StudioManifest
{
    public int SchemaVersion { get; init; } = 1;
    public StudioVersion[] Versions { get; init; } = [];

    public static StudioManifest Read(string path)
    {
        var manifest = JsonSerializer.Deserialize<StudioManifest>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("Empty version manifest.");
        if (manifest.SchemaVersion != 1 || manifest.Versions.Length == 0)
            throw new InvalidDataException("Unsupported or empty version manifest.");
        var versionIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var version in manifest.Versions)
        {
            StudioPaths.ValidateName(version.Id);
            if (!versionIds.Add(version.Id) || string.IsNullOrWhiteSpace(version.Title))
                throw new InvalidDataException("Duplicate version ID or missing title.");
            if (version.SourceDirectory is null && version.GitRef is null)
                throw new InvalidDataException("A version needs a source directory or Git ref.");
            if (version.Nodes.Select(n => n.Id).Distinct(StringComparer.Ordinal).Count() != version.Nodes.Length)
                throw new InvalidDataException("Duplicate node ID.");
        }
        return manifest;
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
}

public sealed record SnapshotInfo(string Name, string Version, string Commit, DateTimeOffset CapturedAt);

public static class StudioPaths
{
    public static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_') ||
            name.All(c => c == '.' || c == '-'))
            throw new ArgumentException("Use 1-80 ASCII letters, digits, underscores or hyphens.", nameof(name));
        var stem = name.Split('.')[0];
        if (new[] { "CON", "PRN", "AUX", "NUL" }.Contains(stem, StringComparer.OrdinalIgnoreCase) ||
            (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && char.IsAsciiDigit(stem[3])))
            throw new ArgumentException("Reserved Windows name.", nameof(name));
    }

    public static string Child(string parent, params string[] segments)
    {
        var parentPath = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(Path.Combine([parent, .. segments]));
        if (!target.StartsWith(parentPath, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Path escapes the development data root.");
        var cursor = target;
        while (cursor.Length >= parentPath.Length)
        {
            if (Path.Exists(cursor) && (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Development state cannot traverse a filesystem link.");
            cursor = Path.GetDirectoryName(cursor) ?? "";
        }
        var root = parentPath.TrimEnd(Path.DirectorySeparatorChar);
        if (Directory.Exists(root) && (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Development root cannot be a filesystem link.");
        return target;
    }

    public static void CopyTree(string source, string target)
    {
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException(source);
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Refusing to copy linked state.");
        if (Path.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Refusing to write through a linked directory.");
        Directory.CreateDirectory(target);
        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Refusing to copy linked state.");
            var output = Path.Combine(target, Path.GetFileName(entry));
            if (Directory.Exists(entry)) CopyTree(entry, output);
            else File.Copy(entry, output, overwrite: false);
        }
    }
}

public sealed class SnapshotStore(string developmentRoot)
{
    public IReadOnlyList<SnapshotInfo> List(string version, Action<string>? reportWarning = null)
    {
        StudioPaths.ValidateName(version);
        var root = StudioPaths.Child(developmentRoot, "snapshots", version);
        if (!Directory.Exists(root)) return [];
        var results = new List<SnapshotInfo>();
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            if (Path.GetFileName(directory).StartsWith('.')) continue;
            try
            {
                StudioPaths.ValidateName(Path.GetFileName(directory));
                StudioPaths.Child(root, Path.GetFileName(directory));
                var metadata = Path.Combine(directory, "snapshot.json");
                var item = JsonSerializer.Deserialize<SnapshotInfo>(File.ReadAllText(metadata), StudioManifest.JsonOptions);
                if (item is null || item.Version != version || item.Name != Path.GetFileName(directory))
                    throw new InvalidDataException("Snapshot identity does not match its directory.");
                results.Add(item);
            }
            catch (Exception error) when (error is IOException or JsonException or ArgumentException)
            {
                reportWarning?.Invoke(directory + ": " + error.Message);
            }
        }
        return results.OrderByDescending(s => s.CapturedAt).ToArray();
    }

    public SnapshotInfo Capture(string version, string name, string profilePath, string commit)
    {
        StudioPaths.ValidateName(version);
        StudioPaths.ValidateName(name);
        // Only a completed session profile inside this studio may become a snapshot.
        var sessionsRoot = StudioPaths.Child(developmentRoot, "sessions");
        var profile = StudioPaths.Child(sessionsRoot, Path.GetRelativePath(sessionsRoot, profilePath));
        if (Path.GetFileName(profile) != "Profiles" || Path.GetFileName(Path.GetDirectoryName(profile)) != "runtime")
            throw new IOException("Capture requires a completed session runtime/Profiles directory.");
        var parent = StudioPaths.Child(developmentRoot, "snapshots", version);
        var target = StudioPaths.Child(developmentRoot, "snapshots", version, name);
        if (Directory.Exists(target)) throw new IOException("Snapshot already exists; choose another name.");
        var staging = StudioPaths.Child(developmentRoot, "snapshots", version, ".staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        StudioPaths.CopyTree(profile, Path.Combine(staging, "Profiles"));
        var info = new SnapshotInfo(name, version, commit, DateTimeOffset.UtcNow);
        File.WriteAllText(Path.Combine(staging, "snapshot.json"), JsonSerializer.Serialize(info, StudioManifest.JsonOptions));
        Directory.Move(staging, target);
        return info;
    }

    public SnapshotInfo Restore(string version, string name, string newProfilePath)
    {
        StudioPaths.ValidateName(version);
        StudioPaths.ValidateName(name);
        var source = StudioPaths.Child(developmentRoot, "snapshots", version, name);
        var target = StudioPaths.Child(developmentRoot, Path.GetRelativePath(developmentRoot, newProfilePath));
        if (Directory.Exists(target)) throw new IOException("Restore target must be a fresh session profile.");
        var metadata = JsonSerializer.Deserialize<SnapshotInfo>(File.ReadAllText(Path.Combine(source, "snapshot.json")), StudioManifest.JsonOptions)
            ?? throw new InvalidDataException("Missing snapshot metadata.");
        if (metadata.Version != version || metadata.Name != name) throw new InvalidDataException("Snapshot identity mismatch.");
        StudioPaths.CopyTree(Path.Combine(source, "Profiles"), target);
        return metadata;
    }
}
