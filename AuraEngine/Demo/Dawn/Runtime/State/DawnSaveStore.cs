using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Atomic local saves. Backup recovery requires an explicit LoadBackup call.</summary>
public sealed class DawnSaveStore
{
    private const int MaxSaveBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    private readonly object _sync = new();
    private readonly DawnCatalog _catalog;
    private bool _backupChosen;
    public string MainPath { get; }
    public string BackupPath => this.MainPath + ".bak";
    public string TempPath => this.MainPath + ".tmp";
    public string? LastRecoveryArchivePath { get; private set; }

    public DawnSaveStore(string path, DawnCatalog catalog)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Save path is required.", nameof(path));
        this.MainPath = Path.GetFullPath(path);
        this._catalog = catalog;
    }

    public DawnPlaythroughState Load()
    {
        lock (this._sync) return this.ReadValidated(this.MainPath);
    }

    public DawnPlaythroughState LoadBackup()
    {
        lock (this._sync)
        {
            var state = this.ReadValidated(this.BackupPath);
            this._backupChosen = true;
            return state;
        }
    }

    public void Save(DawnPlaythroughState state)
    {
        lock (this._sync)
        {
            DawnPlaythroughValidator.Validate(state, this._catalog);
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
            CheckSaveSize(data.Length);
            bool existing = File.Exists(this.MainPath);
            bool corrupt = false;
            if (existing)
            {
                try { this.ReadValidated(this.MainPath); }
                catch (InvalidDataException)
                {
                    if (!this._backupChosen) throw new InvalidDataException("The existing save is invalid. It was preserved. Choose a validated backup explicitly before saving a recovery.");
                    corrupt = true;
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(this.MainPath)!);
            try
            {
                using (var stream = new FileStream(this.TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data);
                    stream.Flush(flushToDisk: true);
                }
                if (corrupt)
                {
                    string archive = this.MainPath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffff") + "-" + Guid.NewGuid().ToString("N");
                    File.Copy(this.MainPath, archive, overwrite: false);
                    File.Move(this.TempPath, this.MainPath, overwrite: true);
                    this.LastRecoveryArchivePath = archive;
                }
                else if (existing) File.Replace(this.TempPath, this.MainPath, this.BackupPath, ignoreMetadataErrors: true);
                else File.Move(this.TempPath, this.MainPath);
                this._backupChosen = false;
            }
            finally
            {
                if (File.Exists(this.TempPath)) File.Delete(this.TempPath);
            }
        }
    }

    private static void CheckSaveSize(long bytes)
    {
        if (bytes > MaxSaveBytes) throw new InvalidDataException("Dawn save exceeds the supported size.");
    }

    private DawnPlaythroughState ReadValidated(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Dawn save not found; no automatic new-game or backup replacement was performed.", path);
        CheckSaveSize(new FileInfo(path).Length);
        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Dawn save root must be an object.");
            foreach (string field in new[] { "SaveVersion", "DemoVersion", "RunKind", "CheckpointId", "SessionId", "SaveId", "Seed", "Simulation", "RegionId", "PlayerX", "PlayerY", "PlayerHP", "GameSeconds", "ResourceNodes", "EnemyStates" })
                if (!document.RootElement.TryGetProperty(field, out _)) throw new InvalidDataException("Required save field is missing: " + field);
            var state = JsonSerializer.Deserialize<DawnPlaythroughState>(json, JsonOptions) ?? throw new InvalidDataException("Dawn save is null.");
            DawnStateConfiguration.UpgradeSceneryResources(state, this._catalog);
            DawnPlaythroughValidator.Validate(state, this._catalog);
            return state;
        }
        catch (JsonException exception) { throw new InvalidDataException("Dawn save JSON is invalid; the original file was preserved.", exception); }
    }
}
