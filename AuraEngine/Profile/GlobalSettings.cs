using AuraEngine.Framework.Initialize;
using System;
using System.IO;
using System.Text.Json;

namespace AuraEngine.Profile;

/// <summary>
/// Manages global game settings persistence.
/// Settings are loaded on game startup and saved when the user applies changes.
/// All index values correspond to the option indices in the settings panel UI.
/// </summary>
public class GlobalSettings
{
    public static GlobalSettings Instance { get; private set; } = null!;

    public const string SETTINGS_FILE_NAME = "global_settings.json";

    #region General

    /// <summary>
    /// Language index: 0 = English, 1 = Simplified Chinese
    /// </summary>
    public int LanguageIndex { get; set; } = 0;

    /// <summary>
    /// Tutorial enabled: true = On, false = Off
    /// </summary>
    public bool TutorialEnabled { get; set; } = true;

    /// <summary>
    /// Tooltips enabled: true = On, false = Off
    /// </summary>
    public bool TooltipsEnabled { get; set; } = true;

    #endregion

    #region Audio

    /// <summary>
    /// Master volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    public int MasterVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Music volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    public int MusicVolumeIndex { get; set; } = 4;

    /// <summary>
    /// SFX volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    public int SfxVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Ambient volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    public int AmbientVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Voice volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    public int VoiceVolumeIndex { get; set; } = 4;

    #endregion

    #region Video

    /// <summary>
    /// Fullscreen enabled: true = On, false = Off
    /// </summary>
    public bool Fullscreen { get; set; } = false;

    /// <summary>
    /// Resolution index: 0=800x480, 1=1280x720, 2=1920x1080, 3=2560x1440
    /// </summary>
    public int ResolutionIndex { get; set; } = 0;

    /// <summary>
    /// VSync enabled: true = On, false = Off
    /// </summary>
    public bool VSyncEnabled { get; set; } = true;

    /// <summary>
    /// Anti-aliasing index: 0=Off, 1=2x, 2=4x, 3=8x
    /// </summary>
    public int AntiAliasingIndex { get; set; } = 0;

    /// <summary>
    /// Shadow quality index: 0=Off, 1=Low, 2=Medium, 3=High, 4=Ultra
    /// </summary>
    public int ShadowQualityIndex { get; set; } = 2;

    /// <summary>
    /// Draw distance index: 0=Near, 1=Medium, 2=Far, 3=Ultra
    /// </summary>
    public int DrawDistanceIndex { get; set; } = 1;

    #endregion

    #region Controls

    /// <summary>
    /// Mouse sensitivity index: 0-9 corresponding to 1-10
    /// </summary>
    public int MouseSensitivityIndex { get; set; } = 4;

    /// <summary>
    /// Invert Y-axis: true = On, false = Off
    /// </summary>
    public bool InvertYAxis { get; set; } = false;

    /// <summary>
    /// Vibration enabled: true = On, false = Off
    /// </summary>
    public bool VibrationEnabled { get; set; } = true;

    #endregion

    #region Keyboard

    /// <summary>
    /// Move up key index: 0=W, 1=Up Arrow
    /// </summary>
    public int MoveUpKeyIndex { get; set; } = 0;

    /// <summary>
    /// Move down key index: 0=S, 1=Down Arrow
    /// </summary>
    public int MoveDownKeyIndex { get; set; } = 0;

    /// <summary>
    /// Move left key index: 0=A, 1=Left Arrow
    /// </summary>
    public int MoveLeftKeyIndex { get; set; } = 0;

    /// <summary>
    /// Move right key index: 0=D, 1=Right Arrow
    /// </summary>
    public int MoveRightKeyIndex { get; set; } = 0;

    /// <summary>
    /// Jump key index: 0=Space, 1=E
    /// </summary>
    public int JumpKeyIndex { get; set; } = 0;

    /// <summary>
    /// Interact key index: 0=E, 1=F
    /// </summary>
    public int InteractKeyIndex { get; set; } = 0;

    #endregion

    #region Gameplay

    /// <summary>
    /// Camera shake enabled: true = On, false = Off
    /// </summary>
    public bool CameraShakeEnabled { get; set; } = true;

    /// <summary>
    /// Screen flash enabled: true = On, false = Off
    /// </summary>
    public bool ScreenFlashEnabled { get; set; } = true;

    /// <summary>
    /// HUD scale index: 0=75%, 1=100%, 2=125%, 3=150%
    /// </summary>
    public int HudScaleIndex { get; set; } = 1;

    #endregion

    #region Accessibility

    /// <summary>
    /// Colorblind mode index: 0=Off, 1=Deuteranopia, 2=Protanopia, 3=Tritanopia
    /// </summary>
    public int ColorblindModeIndex { get; set; } = 0;

    /// <summary>
    /// Subtitles enabled: true = On, false = Off
    /// </summary>
    public bool SubtitlesEnabled { get; set; } = true;

    /// <summary>
    /// Text size index: 0=Small, 1=Medium, 2=Large
    /// </summary>
    public int TextSizeIndex { get; set; } = 1;

    #endregion

    #region Others

    /// <summary>
    /// Auto-save enabled: true = On, false = Off
    /// </summary>
    public bool AutoSaveEnabled { get; set; } = true;

    /// <summary>
    /// Show FPS enabled: true = On, false = Off
    /// </summary>
    public bool ShowFpsEnabled { get; set; } = false;

    /// <summary>
    /// Debug mode enabled: true = On, false = Off
    /// </summary>
    public bool DebugModeEnabled { get; set; } = false;

    /// <summary>
    /// Analytics enabled: true = On, false = Off
    /// </summary>
    public bool AnalyticsEnabled { get; set; } = false;

    #endregion

    #region Initialization and Persistence

    [GameInitializer(4)]
    public static void Initialize()
    {
        try
        {
            string filePath = Path.Combine(FileBuffer.ProfileDirectory, SETTINGS_FILE_NAME);
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                GlobalSettings? settings = JsonSerializer.Deserialize<GlobalSettings>(json);
                if (settings != null)
                {
                    Instance = settings;
                    return;
                }
            }
        }
        catch (Exception)
        {
            // If loading fails, use defaults
        }

        // Create default instance if loading failed or file doesn't exist
        Instance = new GlobalSettings();
        SaveInstance();
    }

    /// <summary>
    /// Saves the current settings to disk.
    /// </summary>
    public static void SaveInstance()
    {
        try
        {
            string filePath = Path.Combine(FileBuffer.ProfileDirectory, SETTINGS_FILE_NAME);
            JsonSerializerOptions options = new()
            {
                WriteIndented = true
            };
            string json = JsonSerializer.Serialize(Instance, options);
            File.WriteAllText(filePath, json);
        }
        catch (Exception)
        {
            // Silently fail if unable to save
        }
    }

    #endregion

    #region Clone and Copy

    /// <summary>
    /// Creates a copy of the current settings.
    /// </summary>
    public GlobalSettings Clone()
    {
        return new GlobalSettings
        {
            // General
            LanguageIndex = this.LanguageIndex,
            TutorialEnabled = this.TutorialEnabled,
            TooltipsEnabled = this.TooltipsEnabled,
            // Audio
            MasterVolumeIndex = this.MasterVolumeIndex,
            MusicVolumeIndex = this.MusicVolumeIndex,
            SfxVolumeIndex = this.SfxVolumeIndex,
            AmbientVolumeIndex = this.AmbientVolumeIndex,
            VoiceVolumeIndex = this.VoiceVolumeIndex,
            // Video
            Fullscreen = this.Fullscreen,
            ResolutionIndex = this.ResolutionIndex,
            VSyncEnabled = this.VSyncEnabled,
            AntiAliasingIndex = this.AntiAliasingIndex,
            ShadowQualityIndex = this.ShadowQualityIndex,
            DrawDistanceIndex = this.DrawDistanceIndex,
            // Controls
            MouseSensitivityIndex = this.MouseSensitivityIndex,
            InvertYAxis = this.InvertYAxis,
            VibrationEnabled = this.VibrationEnabled,
            // Keyboard
            MoveUpKeyIndex = this.MoveUpKeyIndex,
            MoveDownKeyIndex = this.MoveDownKeyIndex,
            MoveLeftKeyIndex = this.MoveLeftKeyIndex,
            MoveRightKeyIndex = this.MoveRightKeyIndex,
            JumpKeyIndex = this.JumpKeyIndex,
            InteractKeyIndex = this.InteractKeyIndex,
            // Gameplay
            CameraShakeEnabled = this.CameraShakeEnabled,
            ScreenFlashEnabled = this.ScreenFlashEnabled,
            HudScaleIndex = this.HudScaleIndex,
            // Accessibility
            ColorblindModeIndex = this.ColorblindModeIndex,
            SubtitlesEnabled = this.SubtitlesEnabled,
            TextSizeIndex = this.TextSizeIndex,
            // Others
            AutoSaveEnabled = this.AutoSaveEnabled,
            ShowFpsEnabled = this.ShowFpsEnabled,
            DebugModeEnabled = this.DebugModeEnabled,
            AnalyticsEnabled = this.AnalyticsEnabled
        };
    }

    /// <summary>
    /// Copies values from another GlobalSettings instance.
    /// </summary>
    public void CopyFrom(GlobalSettings other)
    {
        // General
        this.LanguageIndex = other.LanguageIndex;
        this.TutorialEnabled = other.TutorialEnabled;
        this.TooltipsEnabled = other.TooltipsEnabled;
        // Audio
        this.MasterVolumeIndex = other.MasterVolumeIndex;
        this.MusicVolumeIndex = other.MusicVolumeIndex;
        this.SfxVolumeIndex = other.SfxVolumeIndex;
        this.AmbientVolumeIndex = other.AmbientVolumeIndex;
        this.VoiceVolumeIndex = other.VoiceVolumeIndex;
        // Video
        this.Fullscreen = other.Fullscreen;
        this.ResolutionIndex = other.ResolutionIndex;
        this.VSyncEnabled = other.VSyncEnabled;
        this.AntiAliasingIndex = other.AntiAliasingIndex;
        this.ShadowQualityIndex = other.ShadowQualityIndex;
        this.DrawDistanceIndex = other.DrawDistanceIndex;
        // Controls
        this.MouseSensitivityIndex = other.MouseSensitivityIndex;
        this.InvertYAxis = other.InvertYAxis;
        this.VibrationEnabled = other.VibrationEnabled;
        // Keyboard
        this.MoveUpKeyIndex = other.MoveUpKeyIndex;
        this.MoveDownKeyIndex = other.MoveDownKeyIndex;
        this.MoveLeftKeyIndex = other.MoveLeftKeyIndex;
        this.MoveRightKeyIndex = other.MoveRightKeyIndex;
        this.JumpKeyIndex = other.JumpKeyIndex;
        this.InteractKeyIndex = other.InteractKeyIndex;
        // Gameplay
        this.CameraShakeEnabled = other.CameraShakeEnabled;
        this.ScreenFlashEnabled = other.ScreenFlashEnabled;
        this.HudScaleIndex = other.HudScaleIndex;
        // Accessibility
        this.ColorblindModeIndex = other.ColorblindModeIndex;
        this.SubtitlesEnabled = other.SubtitlesEnabled;
        this.TextSizeIndex = other.TextSizeIndex;
        // Others
        this.AutoSaveEnabled = other.AutoSaveEnabled;
        this.ShowFpsEnabled = other.ShowFpsEnabled;
        this.DebugModeEnabled = other.DebugModeEnabled;
        this.AnalyticsEnabled = other.AnalyticsEnabled;
    }

    /// <summary>
    /// Resets all settings to their default values.
    /// </summary>
    public static void ResetToDefaults()
    {
        Instance = new GlobalSettings();
    }

    #endregion
}
