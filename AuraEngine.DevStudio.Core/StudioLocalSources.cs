using System.Text.Json;

namespace AuraEngine.DevStudio.Core;

/// <summary>Per-checkout user choices; never modifies the shared version manifest.</summary>
public sealed class StudioLocalSources(string developmentRoot)
{
    public string SettingsPath => StudioPaths.Child(developmentRoot, "local-sources.json");

    private Dictionary<string, string> Read()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var path = SettingsPath;
        try
        {
            string json;
            try { json = File.ReadAllText(path); }
            catch (FileNotFoundException) { return result; }
            catch (DirectoryNotFoundException) { return result; }
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Any(g => g.Count() > 1))
                throw new InvalidDataException("本机源码配置包含重复字段。");
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schemaVersion", out var schema) ||
                schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var number) || number != 1 ||
                !root.TryGetProperty("sources", out var sources) || sources.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("本机源码配置格式或版本无效。");
            foreach (var property in sources.EnumerateObject())
            {
                StudioPaths.ValidateName(property.Name);
                var value = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value) || !result.TryAdd(property.Name, value))
                    throw new InvalidDataException("本机源码配置包含无效或重复的版本路径。");
            }
            return result;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or InvalidDataException)
        {
            throw new InvalidDataException($"本机源码配置损坏或格式无效，请保留并检查：{path}", error);
        }
    }

    /// <summary>Validates a user choice without changing any source or profile files.</summary>
    public static string ValidateExplicitDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new InvalidDataException("请选择完整的引擎仓库目录路径。");
        var full = Path.GetFullPath(path);
        if (!File.Exists(Path.Combine(full, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj")) ||
            !(Directory.Exists(Path.Combine(full, ".git")) || File.Exists(Path.Combine(full, ".git"))))
            throw new InvalidDataException($"本机指定目录不是有效的引擎 Git 工作区，请重新选择或清除：{full}");
        return full;
    }

    public void Set(string versionId, string path)
    {
        StudioPaths.ValidateName(versionId);
        var entries = Read(); // A damaged configuration is never silently replaced.
        entries[versionId] = ValidateExplicitDirectory(path);
        Write(entries);
    }

    public void Clear(string versionId)
    {
        StudioPaths.ValidateName(versionId);
        var entries = Read();
        if (entries.Remove(versionId)) Write(entries);
    }

    private void Write(Dictionary<string, string> entries)
    {
        Directory.CreateDirectory(developmentRoot);
        var destination = SettingsPath;
        var temporary = StudioPaths.Child(developmentRoot, "local-sources-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new { schemaVersion = 1, sources = entries }, StudioManifest.JsonOptions));
            File.Move(temporary, destination, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public StudioSourceChoice Choose(string repositoryRoot, StudioVersion version)
    {
        StudioPaths.ValidateName(version.Id);
        var entries = Read();
        if (entries.TryGetValue(version.Id, out var selected))
            return new("local", ValidateExplicitDirectory(selected), null);
        if (version.SourceDirectory is not null)
        {
            var directory = Path.GetFullPath(Path.Combine(repositoryRoot, version.SourceDirectory));
            if (File.Exists(Path.Combine(directory, "AuraEngine.DesktopGL", "AuraEngine.DesktopGL.csproj")))
                return new("manifest", directory, null);
        }
        if (version.GitRef is null) throw new DirectoryNotFoundException("未找到版本源码目录或 Git 引用。");
        return new("git", null, version.GitRef);
    }
}

public sealed record StudioSourceChoice(string Kind, string? Directory, string? GitRef);
