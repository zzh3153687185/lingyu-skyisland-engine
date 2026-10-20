using AuraEngine.Demo.Dawn.Simulation;
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace AuraEngine.Demo.Dawn.Runtime.State;

/// <summary>Disk-backed launch decisions shared by runtime and headless protocol tests.</summary>
public static class DawnLaunchState
{
    public const string SnapshotResumeMarker = "snapshot-resume-v1";
    public const string ResumeMarkerName = "dawn-resume.flag";

    public static DawnPlaythroughState CreateNew(DawnCatalog catalog, bool developer)
        => developer ? DawnCheckpoints.Create("dawn.new_game", catalog) : DawnCheckpoints.CreateNormal(catalog);

    public static string SavePathFor(string profilesDirectory, bool developer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profilesDirectory);
        return Path.GetFullPath(Path.Combine(profilesDirectory, "Dawn", developer ? "developer" : "player", "journey.json"));
    }

    public static DawnPreparedCheckpoint PrepareCheckpoint(string id, string profilesDirectory,
        DawnCatalog catalog, bool allowSnapshotResume)
    {
        if (!DawnCheckpoints.Ids.Contains(id)) throw new InvalidDataException("Unknown Dawn checkpoint: " + id);
        string marker = Path.GetFullPath(Path.Combine(profilesDirectory, ResumeMarkerName));
        if (allowSnapshotResume && File.Exists(marker))
        {
            ValidateMarker(marker);
            var loaded = new DawnSaveStore(SavePathFor(profilesDirectory, true), catalog).Load();
            _ = DawnWorldProfiles.DirectoryFor(loaded, developer: true);
            return new(loaded, marker);
        }
        return new(DawnCheckpoints.Create(id, catalog), null);
    }

    public static DawnPlaythroughState Continue(string profilesDirectory, DawnCatalog catalog, bool developer, bool backup)
    {
        var store = new DawnSaveStore(SavePathFor(profilesDirectory, developer), catalog);
        var state = backup ? store.LoadBackup() : store.Load();
        // Validate mode before a recovery can replace the main file, not only during world loading.
        _ = DawnWorldProfiles.DirectoryFor(state, developer);
        if (backup) store.Save(state);
        return state;
    }

    internal static void ValidateMarker(string path)
    {
        byte[] expected = Encoding.UTF8.GetBytes(SnapshotResumeMarker);
        if (new FileInfo(path).Length != expected.Length || !File.ReadAllBytes(path).SequenceEqual(expected))
            throw new InvalidDataException("Unknown Dawn snapshot-resume protocol. The marker and saves were preserved.");
    }
}

/// <summary>The resume marker is consumed only after runtime accepts the prepared world.</summary>
public sealed class DawnPreparedCheckpoint
{
    private readonly string? _marker;
    private bool _accepted;
    public DawnPlaythroughState State { get; }
    public bool ResumesSnapshot => this._marker is not null;

    internal DawnPreparedCheckpoint(DawnPlaythroughState state, string? marker)
    {
        this.State = state;
        this._marker = marker;
    }

    public void Accept()
    {
        if (this._accepted) return;
        if (this._marker is not null)
        {
            DawnLaunchState.ValidateMarker(this._marker);
            File.Delete(this._marker);
        }
        this._accepted = true;
    }
}
