namespace AuraEngine.Profile;

/// <summary>
/// Data class for storing game settings values.
/// Used by the settings panel to hold pending changes before applying.
/// </summary>
public class SettingsData
{
    public float MasterVolume { get; set; } = 1.0f;
    public float MusicVolume { get; set; } = 1.0f;
    public float SfxVolume { get; set; } = 1.0f;
    public bool Fullscreen { get; set; } = false;
    public int ResolutionIndex { get; set; } = 0;

    /// <summary>
    /// Creates a copy of the current settings data.
    /// </summary>
    public SettingsData Clone()
    {
        return new SettingsData
        {
            MasterVolume = this.MasterVolume,
            MusicVolume = this.MusicVolume,
            SfxVolume = this.SfxVolume,
            Fullscreen = this.Fullscreen,
            ResolutionIndex = this.ResolutionIndex
        };
    }

    /// <summary>
    /// Copies values from another SettingsData instance.
    /// </summary>
    public void CopyFrom(SettingsData other)
    {
        this.MasterVolume = other.MasterVolume;
        this.MusicVolume = other.MusicVolume;
        this.SfxVolume = other.SfxVolume;
        this.Fullscreen = other.Fullscreen;
        this.ResolutionIndex = other.ResolutionIndex;
    }
}
