using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AuraEngine.Utilities;

/// <summary>Loads pinned precompiled effects; only an explicitly supplied developer compiler may create a cache.</summary>
public static class LoadingUtil
{
    public const string ShaderCompilerIdentity = "MonoGame-mgfxc/3.8.4/OpenGL";
    public sealed record ShaderCacheInfo(int SchemaVersion, string Compiler, string SourceName, string SourceFingerprint, string BytecodeSha256);
    private static readonly JsonSerializerOptions CacheJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public static string GetFileHash(string filePath) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath)));

    /// <summary>Shared package/runtime recipe: sorted shader-relative names + NUL + each source's binary SHA-256.</summary>
    public static string GetShaderSourceFingerprint(string shaderDirectory)
    {
        string[] extensions = [".fx", ".fxh", ".hlsl", ".h", ".inc"];
        string[] files = Directory.EnumerateFiles(shaderDirectory, "*", SearchOption.AllDirectories)
            .Where(file => extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .OrderBy(file => Path.GetRelativePath(shaderDirectory, file).Replace('\\', '/'), StringComparer.Ordinal).ToArray();
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string file in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(shaderDirectory, file).Replace('\\', '/') + "\0"));
            hash.AppendData(SHA256.HashData(File.ReadAllBytes(file)));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public static bool IsShaderCacheValid(string shaderDirectory, string bytecodePath, string metadataPath)
    {
        if (!File.Exists(bytecodePath) || !File.Exists(metadataPath)) return false;
        try
        {
            ShaderCacheInfo? cache = JsonSerializer.Deserialize<ShaderCacheInfo>(File.ReadAllText(metadataPath), CacheJson);
            return cache is { SchemaVersion: 1 } && cache.Compiler == ShaderCompilerIdentity
                && cache.SourceName == Path.GetFileNameWithoutExtension(bytecodePath) + ".fx"
                && cache.SourceFingerprint == GetShaderSourceFingerprint(shaderDirectory)
                && cache.BytecodeSha256 == GetFileHash(bytecodePath);
        }
        catch (JsonException) { return false; }
    }

    public static Effect LoadEffect(string path)
    {
        if (!Path.HasExtension(path)) path += ".fx";
        string source = Path.GetFullPath(path);
        if (!File.Exists(source)) throw new ContentLoadException(LoadingErrors.Format("ShaderSourceMissing", source));
        string directory = Path.GetDirectoryName(source)!;
        string compiledDirectory = Path.Combine(directory, "Compiled");
        string bytecode = Path.Combine(compiledDirectory, Path.GetFileNameWithoutExtension(source) + ".mgfxo");
        string metadata = bytecode + ".json";
        try
        {
            if (!IsShaderCacheValid(directory, bytecode, metadata))
            {
                string? compiler = Environment.GetEnvironmentVariable("AURA_MGFXC_DLL");
                if (string.IsNullOrWhiteSpace(compiler))
                    throw new ContentLoadException(LoadingErrors.Format("ShaderCacheUnavailable", source));
                CompileShader(source, bytecode, compiler);
                ShaderCacheInfo cache = new(1, ShaderCompilerIdentity, Path.GetFileName(source), GetShaderSourceFingerprint(directory), GetFileHash(bytecode));
                string temporary = metadata + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(cache, CacheJson));
                File.Move(temporary, metadata, true);
            }
            return new Effect(GameStates.Global.Device, File.ReadAllBytes(bytecode));
        }
        catch (Exception exception)
        {
            throw new ContentLoadException(LoadingErrors.Format("ShaderLoadFailed", source, bytecode), exception);
        }
    }

    private static void CompileShader(string source, string output, string compiler)
    {
        Version? version = File.Exists(compiler) ? AssemblyName.GetAssemblyName(compiler).Version : null;
        if (version is not { Major: 3, Minor: 8, Build: 4 })
            throw new ContentLoadException(LoadingErrors.Format("ShaderCompilerInvalid", compiler));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temporary = output + ".tmp-" + Environment.ProcessId;
        ProcessStartInfo start = new("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string argument in new[] { Path.GetFullPath(compiler), source, temporary, "/Profile:OpenGL" }) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new IOException(LoadingErrors.Format("ShaderCompilerInvalid", compiler));
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(), stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(LoadingErrors.Format("ShaderCompileTimedOut", source));
        }
        Task.WaitAll(stdout, stderr);
        if (process.ExitCode != 0 || !File.Exists(temporary))
            throw new ContentLoadException(LoadingErrors.Format("ShaderCompileFailed", source, process.ExitCode, compiler, Environment.NewLine, stdout.Result + stderr.Result));
        File.Move(temporary, output, true);
    }
}
