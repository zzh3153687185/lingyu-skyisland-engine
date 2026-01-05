using AuraEngine.Framework.Initialize;
using Microsoft.Xna.Framework.Input;
using System;
using System.IO;
using System.Text.Json;

// Category keys for localization
// Order: General=0, Audio=10, Video=20, Controls=30, Keyboard=40, Gameplay=50, Accessibility=60, Others=70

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
    [SettingOption("UISettingsCategoryGeneral", 0, "UISettingsLanguage", 0,
        new[] { "UISettingsLanguageEnglish", "UISettingsLanguageChinese" })]
    public int LanguageIndex { get; set; } = 0;

    /// <summary>
    /// Tutorial enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryGeneral", 0, "UISettingsTutorial", 1,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool TutorialEnabled { get; set; } = true;

    /// <summary>
    /// Tooltips enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryGeneral", 0, "UISettingsTooltips", 2,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool TooltipsEnabled { get; set; } = true;

    #endregion

    #region Audio

    /// <summary>
    /// Master volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    [SettingOption("UISettingsCategoryAudio", 10, "UISettingsAudioPlaceholder1", 0,
        new[] { "UISettingsPercent0", "UISettingsPercent25", "UISettingsPercent50", "UISettingsPercent75", "UISettingsPercent100" })]
    public int MasterVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Music volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    [SettingOption("UISettingsCategoryAudio", 10, "UISettingsAudioPlaceholder2", 1,
        new[] { "UISettingsPercent0", "UISettingsPercent25", "UISettingsPercent50", "UISettingsPercent75", "UISettingsPercent100" })]
    public int MusicVolumeIndex { get; set; } = 4;

    /// <summary>
    /// SFX volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    [SettingOption("UISettingsCategoryAudio", 10, "UISettingsAudioPlaceholder3", 2,
        new[] { "UISettingsPercent0", "UISettingsPercent25", "UISettingsPercent50", "UISettingsPercent75", "UISettingsPercent100" })]
    public int SfxVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Ambient volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    [SettingOption("UISettingsCategoryAudio", 10, "UISettingsAmbientVolume", 3,
        new[] { "UISettingsPercent0", "UISettingsPercent25", "UISettingsPercent50", "UISettingsPercent75", "UISettingsPercent100" })]
    public int AmbientVolumeIndex { get; set; } = 4;

    /// <summary>
    /// Voice volume index: 0=0%, 1=25%, 2=50%, 3=75%, 4=100%
    /// </summary>
    [SettingOption("UISettingsCategoryAudio", 10, "UISettingsVoiceVolume", 4,
        new[] { "UISettingsPercent0", "UISettingsPercent25", "UISettingsPercent50", "UISettingsPercent75", "UISettingsPercent100" })]
    public int VoiceVolumeIndex { get; set; } = 4;

    #endregion

    #region Video

    /// <summary>
    /// Fullscreen enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsFullscreen", 0,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool Fullscreen { get; set; } = false;

    /// <summary>
    /// Resolution index: 0=800x480, 1=1280x720, 2=1920x1080, 3=2560x1440
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsVideoPlaceholder1", 1,
        new[] { "UISettingsResolution800", "UISettingsResolution1280", "UISettingsResolution1920", "UISettingsResolution2560" })]
    public int ResolutionIndex { get; set; } = 0;

    /// <summary>
    /// VSync enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsVideoPlaceholder2", 2,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool VSyncEnabled { get; set; } = true;

    /// <summary>
    /// Anti-aliasing index: 0=Off, 1=2x, 2=4x, 3=8x
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsVideoPlaceholder3", 3,
        new[] { "UISettingsOff", "UISettingsAA2x", "UISettingsAA4x", "UISettingsAA8x" })]
    public int AntiAliasingIndex { get; set; } = 0;

    /// <summary>
    /// Shadow quality index: 0=Off, 1=Low, 2=Medium, 3=High, 4=Ultra
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsShadowQuality", 4,
        new[] { "UISettingsOff", "UISettingsQualityLow", "UISettingsQualityMedium", "UISettingsQualityHigh", "UISettingsQualityUltra" })]
    public int ShadowQualityIndex { get; set; } = 2;

    /// <summary>
    /// Draw distance index: 0=Near, 1=Medium, 2=Far, 3=Ultra
    /// </summary>
    [SettingOption("UISettingsCategoryVideo", 20, "UISettingsDrawDistance", 5,
        new[] { "UISettingsDistanceNear", "UISettingsQualityMedium", "UISettingsDistanceFar", "UISettingsQualityUltra" })]
    public int DrawDistanceIndex { get; set; } = 1;

    #endregion

    #region Controls

    /// <summary>
    /// Mouse sensitivity index: 0-9 corresponding to 1-10
    /// </summary>
    [SettingOption("UISettingsCategoryControls", 30, "UISettingsMouseSensitivity", 0,
        new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" })]
    public int MouseSensitivityIndex { get; set; } = 4;

    /// <summary>
    /// Invert Y-axis: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryControls", 30, "UISettingsInvertYAxis", 1,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool InvertYAxis { get; set; } = false;

    /// <summary>
    /// Vibration enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryControls", 30, "UISettingsVibration", 2,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool VibrationEnabled { get; set; } = true;

    #endregion

    #region Keyboard

    /// <summary>
    /// Move up key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsKeyboardPlaceholder1", 0)]
    public Keys MoveUpKey { get; set; } = Keys.W;

    /// <summary>
    /// Move down key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsKeyboardPlaceholder2", 1)]
    public Keys MoveDownKey { get; set; } = Keys.S;

    /// <summary>
    /// Move left key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsKeyboardPlaceholder3", 2)]
    public Keys MoveLeftKey { get; set; } = Keys.A;

    /// <summary>
    /// Move right key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsMoveRight", 3)]
    public Keys MoveRightKey { get; set; } = Keys.D;

    /// <summary>
    /// Jump key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsJump", 4)]
    public Keys JumpKey { get; set; } = Keys.Space;

    /// <summary>
    /// Interact key binding
    /// </summary>
    [SettingKeyBind("UISettingsCategoryKeyboard", 40, "UISettingsInteract", 5)]
    public Keys InteractKey { get; set; } = Keys.E;

    #endregion

    #region Gameplay

    /// <summary>
    /// Camera shake enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryGameplay", 50, "UISettingsCameraShake", 0,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool CameraShakeEnabled { get; set; } = true;

    /// <summary>
    /// Screen flash enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryGameplay", 50, "UISettingsScreenFlash", 1,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool ScreenFlashEnabled { get; set; } = true;

    /// <summary>
    /// HUD scale index: 0=75%, 1=100%, 2=125%, 3=150%
    /// </summary>
    [SettingOption("UISettingsCategoryGameplay", 50, "UISettingsHUDScale", 2,
        new[] { "UISettingsPercent75", "UISettingsPercent100", "UISettingsPercent125", "UISettingsPercent150" })]
    public int HudScaleIndex { get; set; } = 1;

    #endregion

    #region Accessibility

    /// <summary>
    /// Colorblind mode index: 0=Off, 1=Deuteranopia, 2=Protanopia, 3=Tritanopia
    /// </summary>
    [SettingOption("UISettingsCategoryAccessibility", 60, "UISettingsColorblindMode", 0,
        new[] { "UISettingsOff", "UISettingsColorblindDeuteranopia", "UISettingsColorblindProtanopia", "UISettingsColorblindTritanopia" })]
    public int ColorblindModeIndex { get; set; } = 0;

    /// <summary>
    /// Subtitles enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryAccessibility", 60, "UISettingsSubtitles", 1,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool SubtitlesEnabled { get; set; } = true;

    /// <summary>
    /// Text size index: 0=Small, 1=Medium, 2=Large
    /// </summary>
    [SettingOption("UISettingsCategoryAccessibility", 60, "UISettingsTextSize", 2,
        new[] { "UISettingsTextSizeSmall", "UISettingsQualityMedium", "UISettingsTextSizeLarge" })]
    public int TextSizeIndex { get; set; } = 1;

    #endregion

    #region Others

    /// <summary>
    /// Auto-save enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryOthers", 70, "UISettingsOthersPlaceholder1", 0,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool AutoSaveEnabled { get; set; } = true;

    /// <summary>
    /// Show FPS enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryOthers", 70, "UISettingsOthersPlaceholder2", 1,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool ShowFpsEnabled { get; set; } = false;

    /// <summary>
    /// Debug mode enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryOthers", 70, "UISettingsOthersPlaceholder3", 2,
        new[] { "UISettingsOff", "UISettingsOn" })]
    public bool DebugModeEnabled { get; set; } = false;

    /// <summary>
    /// Analytics enabled: true = On, false = Off
    /// </summary>
    [SettingOption("UISettingsCategoryOthers", 70, "UISettingsAnalytics", 3,
        new[] { "UISettingsOff", "UISettingsOn" })]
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
                    SettingsRegistry.RegisterGlobalSettings();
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
        SettingsRegistry.RegisterGlobalSettings();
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
            MoveUpKey = this.MoveUpKey,
            MoveDownKey = this.MoveDownKey,
            MoveLeftKey = this.MoveLeftKey,
            MoveRightKey = this.MoveRightKey,
            JumpKey = this.JumpKey,
            InteractKey = this.InteractKey,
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
        this.MoveUpKey = other.MoveUpKey;
        this.MoveDownKey = other.MoveDownKey;
        this.MoveLeftKey = other.MoveLeftKey;
        this.MoveRightKey = other.MoveRightKey;
        this.JumpKey = other.JumpKey;
        this.InteractKey = other.InteractKey;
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
        Instance.CopyFrom(new GlobalSettings());
    }

    #endregion
}
