using System;
using System.Collections.Generic;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        /// <summary>
        /// Settings page that slides in from the right of the escape menu.
        /// Takes up right 75% of the screen width.
        /// Features a two-level expandable structure with categories and options.
        /// </summary>
        private class SettingsPage : EscapePage
        {
            private const float SCREEN_WIDTH = 800f;
            private const float SCREEN_HEIGHT = 480f;
            private const float RIGHT_AREA_START = 200f;
            private const float RIGHT_AREA_WIDTH = 600f;
            private const int VISIBLE_ROWS = 8;

            #region Data Structures

            private abstract class SettingsItem
            {
                public string Name { get; set; } = string.Empty;
                public virtual bool IsSelectable => false;
            }

            private class CategoryItem : SettingsItem
            {
                public bool IsExpanded { get; set; } = false;
                public List<OptionItem> Children { get; } = new();
                public List<KeyBindItem> KeyBindChildren { get; } = new();
                public override bool IsSelectable => true;
            }

            private class OptionItem : SettingsItem
            {
                public string[] Values { get; set; } = Array.Empty<string>();
                public int SelectedValueIndex { get; set; } = 0;
                public override bool IsSelectable => true;

                public string CurrentValue => Values.Length > 0 ? Values[SelectedValueIndex] : string.Empty;
            }

            private class KeyBindItem : SettingsItem
            {
                public Keys BoundKey { get; set; } = Keys.None;
                public override bool IsSelectable => true;

                public string CurrentValue => GetKeyDisplayName(BoundKey);

                private static string GetKeyDisplayName(Keys key)
                {
                    return key switch
                    {
                        Keys.None => GetLocalizedKey("UIKeyNone"),
                        MOUSE_LEFT_KEY => MenuLocalization.UISettingsMouseLeft ?? string.Empty,
                        MOUSE_RIGHT_KEY => MenuLocalization.UISettingsMouseRight ?? string.Empty,
                        MOUSE_MIDDLE_KEY => MenuLocalization.UISettingsMouseMiddle ?? string.Empty,
                        Keys.Space => GetLocalizedKey("UIKeySpace"),
                        Keys.Up => GetLocalizedKey("UIKeyUpArrow"),
                        Keys.Down => GetLocalizedKey("UIKeyDownArrow"),
                        Keys.Left => GetLocalizedKey("UIKeyLeftArrow"),
                        Keys.Right => GetLocalizedKey("UIKeyRightArrow"),
                        Keys.LeftShift => GetLocalizedKey("UIKeyLeftShift"),
                        Keys.RightShift => GetLocalizedKey("UIKeyRightShift"),
                        Keys.LeftControl => GetLocalizedKey("UIKeyLeftCtrl"),
                        Keys.RightControl => GetLocalizedKey("UIKeyRightCtrl"),
                        Keys.LeftAlt => GetLocalizedKey("UIKeyLeftAlt"),
                        Keys.RightAlt => GetLocalizedKey("UIKeyRightAlt"),
                        Keys.Tab => GetLocalizedKey("UIKeyTab"),
                        Keys.Enter => GetLocalizedKey("UIKeyEnter"),
                        Keys.Escape => GetLocalizedKey("UIKeyEscape"),
                        Keys.Back => GetLocalizedKey("UIKeyBackspace"),
                        Keys.Delete => GetLocalizedKey("UIKeyDelete"),
                        Keys.Insert => GetLocalizedKey("UIKeyInsert"),
                        Keys.Home => GetLocalizedKey("UIKeyHome"),
                        Keys.End => GetLocalizedKey("UIKeyEnd"),
                        Keys.PageUp => GetLocalizedKey("UIKeyPageUp"),
                        Keys.PageDown => GetLocalizedKey("UIKeyPageDown"),
                        Keys.CapsLock => GetLocalizedKey("UIKeyCapsLock"),
                        Keys.NumLock => GetLocalizedKey("UIKeyNumLock"),
                        Keys.OemTilde => GetLocalizedKey("UIKeyTilde"),
                        Keys.OemMinus => GetLocalizedKey("UIKeyMinus"),
                        Keys.OemPlus => GetLocalizedKey("UIKeyPlus"),
                        Keys.OemOpenBrackets => GetLocalizedKey("UIKeyOpenBracket"),
                        Keys.OemCloseBrackets => GetLocalizedKey("UIKeyCloseBracket"),
                        Keys.OemPipe => GetLocalizedKey("UIKeyBackslash"),
                        Keys.OemSemicolon => GetLocalizedKey("UIKeySemicolon"),
                        Keys.OemQuotes => GetLocalizedKey("UIKeyQuote"),
                        Keys.OemComma => GetLocalizedKey("UIKeyComma"),
                        Keys.OemPeriod => GetLocalizedKey("UIKeyPeriod"),
                        Keys.OemQuestion => GetLocalizedKey("UIKeySlash"),
                        _ => FormatRawKeyName(key)
                    };
                }

                private static string GetLocalizedKey(string resourceKey)
                {
                    return MenuLocalization.ResourceManager.GetString(resourceKey) ?? string.Empty;
                }

                private static string FormatRawKeyName(Keys key)
                {
                    string? format = MenuLocalization.ResourceManager.GetString("UIKeyRawFormat");
                    if (string.IsNullOrEmpty(format))
                    {
                        return string.Empty;
                    }
                    return string.Format(format, key);
                }
            }

            private class EmptyItem : SettingsItem
            {
                public override bool IsSelectable => false;
            }

            private class SeparatorItem : SettingsItem
            {
                public override bool IsSelectable => false;
            }

            #endregion

            #region Fields

            private TextEntity<IWorldSceneData> _title = null!;

            // Category data
            private List<CategoryItem> _categories = null!;
            private List<SettingsItem> _flatItems = new();

            // Row display elements (8 visible rows)
            private LightTextButton<IWorldSceneData>[] _rowLabels = null!;
            private LightTextButton<IWorldSceneData>[] _leftButtons = null!;
            private TextEntity<IWorldSceneData>[] _valueLabels = null!;
            private LightTextButton<IWorldSceneData>[] _rightButtons = null!;

            // Navigation buttons
            private LightTextButton<IWorldSceneData> _upButton = null!;
            private LightTextButton<IWorldSceneData> _downButton = null!;

            // Toolbar buttons
            private LightTextButton<IWorldSceneData> _backButton = null!;
            private LightTextButton<IWorldSceneData> _applyButton = null!;
            private LightTextButton<IWorldSceneData> _resetButton = null!;

            // Navigation state
            private int _selectedIndex = 0;
            private int _scrollOffset = 0;

            // Key binding listening mode
            private bool _isListeningForKey = false;
            private KeyBindItem? _listeningKeyBind = null;

            // Pending actions
            private int _pendingRowClick = -1;
            private int _pendingNavigate = 0;
            private bool _pendingToggle = false;
            private int _pendingKeyBindClick = -1;

            private float _slideProgress = 0f;
            private bool _slidingOut = false;
            private float _scaleFactor = 1f;

            // Reference resolution for scaling
            private const float REF_WIDTH = 800f;
            private const float REF_HEIGHT = 480f;

            #endregion

            #region Properties

            /// <summary>
            /// Pending settings that can be modified before applying.
            /// Set this before calling SyncFromSettings().
            /// </summary>
            public GlobalSettings PendingSettings { get; set; } = null!;

            #endregion

            #region Layout Constants (as percentages of 800x480 base resolution)

            // X positions as percentage of width
            private const float NAV_BUTTON_X_PCT = 220f / 800f;      // 0.275
            private const float TITLE_X_PCT = 760f / 800f;           // 0.95
            private const float CENTER_X_PCT = 500f / 800f;          // 0.625
            private const float OPTION_NAME_X_PCT = 480f / 800f;     // 0.6
            private const float VALUE_LEFT_X_PCT = 540f / 800f;      // 0.675
            private const float VALUE_CENTER_X_PCT = 650f / 800f;    // 0.8125
            private const float VALUE_RIGHT_X_PCT = 760f / 800f;     // 0.95
            private const float RESET_X_PCT = 300f / 800f;           // 0.375
            private const float APPLY_X_PCT = 500f / 800f;           // 0.625
            private const float BACK_X_PCT = 700f / 800f;            // 0.875
            private const float RIGHT_AREA_START_PCT = 200f / 800f;  // 0.25

            private const Keys MOUSE_LEFT_KEY = (Keys)1001;
            private const Keys MOUSE_RIGHT_KEY = (Keys)1002;
            private const Keys MOUSE_MIDDLE_KEY = (Keys)1003;

            #endregion

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);

                ISurface surface = this.SceneData.SurfaceManager.EscapeUI;

                // Title
                string titleText = MenuLocalization.UISettingsTitle ?? "Setting";
                this._title = new TextEntity<IWorldSceneData>(titleText)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.105f),
                    Scale = 1f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                    ShadowOffset = vec2.One * 2f,
                    Depth = 0.1f
                };
                vec2 titleSize = this._title.Font.MeasureString(titleText);
                this._title.Anchor = new vec2(titleSize.X, titleSize.Y * 0.5f);
                this.AddInstance(this._title);

                // Initialize categories
                InitializeCategories();
                BuildFlatList();

                // Create row display elements
                this._rowLabels = new LightTextButton<IWorldSceneData>[VISIBLE_ROWS];
                this._leftButtons = new LightTextButton<IWorldSceneData>[VISIBLE_ROWS];
                this._valueLabels = new TextEntity<IWorldSceneData>[VISIBLE_ROWS];
                this._rightButtons = new LightTextButton<IWorldSceneData>[VISIBLE_ROWS];

                for (int i = 0; i < VISIBLE_ROWS; i++)
                {
                    float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                    float y = SCREEN_HEIGHT * yPercent;
                    int rowIndex = i;

                    this._rowLabels[i] = new LightTextButton<IWorldSceneData>(string.Empty)
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, y),
                        Scale = 0.85f
                    };
                    this._rowLabels[i].LeftClick += (_, _) => this._pendingRowClick = rowIndex;
                    this.AddInstance(this._rowLabels[i]);

                    this._leftButtons[i] = new LightTextButton<IWorldSceneData>(string.Empty)
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, y),
                        Scale = 0.85f
                    };
                    this._leftButtons[i].LeftClick += (_, _) => CycleValue(rowIndex, -1);
                    this.AddInstance(this._leftButtons[i]);

                    this._valueLabels[i] = new TextEntity<IWorldSceneData>(string.Empty)
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, y),
                        Scale = 0.85f,
                        Color = col.White,
                        ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                        ShadowOffset = vec2.One * 1.5f,
                        Depth = 0.1f
                    };
                    this.AddInstance(this._valueLabels[i]);

                    this._rightButtons[i] = new LightTextButton<IWorldSceneData>(string.Empty)
                    {
                        Surface = surface,
                        Centre = new vec2(SCREEN_WIDTH + 300, y),
                        Scale = 0.85f
                    };
                    this._rightButtons[i].LeftClick += (_, _) => CycleValue(rowIndex, 1);
                    this.AddInstance(this._rightButtons[i]);
                }

                // Navigation buttons
                this._upButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavUp ?? "^")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.35f),
                    Scale = 0.65f
                };
                this._upButton.LeftClick += (_, _) => this._pendingNavigate = -1;
                this.AddInstance(this._upButton);

                this._downButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavDown ?? "v")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.63f),
                    Scale = 0.65f
                };
                this._downButton.LeftClick += (_, _) => this._pendingNavigate = 1;
                this.AddInstance(this._downButton);

                // Toolbar buttons
                float toolbarY = SCREEN_HEIGHT * 0.885f;

                this._resetButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsReset ?? "Reset")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this._resetButton.LeftClick += (_, _) => OnResetClicked();
                this.AddInstance(this._resetButton);

                this._applyButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsApply ?? "Apply")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this._applyButton.LeftClick += (_, _) => OnApplyClicked();
                this.AddInstance(this._applyButton);

                this._backButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UIBack ?? "Back")
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                    Scale = 0.85f
                };
                this._backButton.LeftClick += (_, args) => this.MoveBack(new FrameEventArgs(args.SceneTime, 0f));
                this.AddInstance(this._backButton);

                this._selectedIndex = FindNextSelectableIndex(-1, 1);
            }

            private void InitializeCategories()
            {
                this._categories = new List<CategoryItem>
                {
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryGeneral ?? "General",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsLanguage ?? "Language", Values = new[] { MenuLocalization.UISettingsLanguageEnglish ?? "English", MenuLocalization.UISettingsLanguageChinese ?? "Simplified Chinese" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsTutorial ?? "Tutorial", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsTooltips ?? "Tooltips", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryAudio ?? "Audio",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsAudioPlaceholder1 ?? "Master Volume", Values = new[] { "0%", "25%", "50%", "75%", "100%" }, SelectedValueIndex = 4 },
                            new OptionItem { Name = MenuLocalization.UISettingsAudioPlaceholder2 ?? "Music Volume", Values = new[] { "0%", "25%", "50%", "75%", "100%" }, SelectedValueIndex = 4 },
                            new OptionItem { Name = MenuLocalization.UISettingsAudioPlaceholder3 ?? "SFX Volume", Values = new[] { "0%", "25%", "50%", "75%", "100%" }, SelectedValueIndex = 4 },
                            new OptionItem { Name = MenuLocalization.UISettingsAmbientVolume ?? "Ambient Volume", Values = new[] { "0%", "25%", "50%", "75%", "100%" }, SelectedValueIndex = 4 },
                            new OptionItem { Name = MenuLocalization.UISettingsVoiceVolume ?? "Voice Volume", Values = new[] { "0%", "25%", "50%", "75%", "100%" }, SelectedValueIndex = 4 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryVideo ?? "Video",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsFullscreen ?? "Fullscreen", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsVideoPlaceholder1 ?? "Resolution", Values = new[] { "800x480", "1280x720", "1920x1080", "2560x1440" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsVideoPlaceholder2 ?? "VSync", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsVideoPlaceholder3 ?? "Anti-Aliasing", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", "2x", "4x", "8x" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsShadowQuality ?? "Shadow Quality", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsQualityLow ?? "Low", MenuLocalization.UISettingsQualityMedium ?? "Medium", MenuLocalization.UISettingsQualityHigh ?? "High", MenuLocalization.UISettingsQualityUltra ?? "Ultra" }, SelectedValueIndex = 2 },
                            new OptionItem { Name = MenuLocalization.UISettingsDrawDistance ?? "Draw Distance", Values = new[] { MenuLocalization.UISettingsDistanceNear ?? "Near", MenuLocalization.UISettingsQualityMedium ?? "Medium", MenuLocalization.UISettingsDistanceFar ?? "Far", MenuLocalization.UISettingsQualityUltra ?? "Ultra" }, SelectedValueIndex = 1 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryControls ?? "Controls",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsMouseSensitivity ?? "Mouse Sensitivity", Values = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" }, SelectedValueIndex = 4 },
                            new OptionItem { Name = MenuLocalization.UISettingsInvertYAxis ?? "Invert Y-Axis", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsVibration ?? "Vibration", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryKeyboard ?? "Keyboard",
                        KeyBindChildren =
                        {
                            new KeyBindItem { Name = MenuLocalization.UISettingsKeyboardPlaceholder1 ?? "Move Up", BoundKey = Keys.W },
                            new KeyBindItem { Name = MenuLocalization.UISettingsKeyboardPlaceholder2 ?? "Move Down", BoundKey = Keys.S },
                            new KeyBindItem { Name = MenuLocalization.UISettingsKeyboardPlaceholder3 ?? "Move Left", BoundKey = Keys.A },
                            new KeyBindItem { Name = MenuLocalization.UISettingsMoveRight ?? "Move Right", BoundKey = Keys.D },
                            new KeyBindItem { Name = MenuLocalization.UISettingsJump ?? "Jump", BoundKey = Keys.Space },
                            new KeyBindItem { Name = MenuLocalization.UISettingsInteract ?? "Interact", BoundKey = Keys.E }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryGameplay ?? "Gameplay",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsCameraShake ?? "Camera Shake", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsScreenFlash ?? "Screen Flash", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsHUDScale ?? "HUD Scale", Values = new[] { "75%", "100%", "125%", "150%" }, SelectedValueIndex = 1 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryAccessibility ?? "Accessibility",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsColorblindMode ?? "Colorblind Mode", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsColorblindDeuteranopia ?? "Deuteranopia", MenuLocalization.UISettingsColorblindProtanopia ?? "Protanopia", MenuLocalization.UISettingsColorblindTritanopia ?? "Tritanopia" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsSubtitles ?? "Subtitles", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsTextSize ?? "Text Size", Values = new[] { MenuLocalization.UISettingsTextSizeSmall ?? "Small", MenuLocalization.UISettingsQualityMedium ?? "Medium", MenuLocalization.UISettingsTextSizeLarge ?? "Large" }, SelectedValueIndex = 1 }
                        }
                    },
                    new CategoryItem
                    {
                        Name = MenuLocalization.UISettingsCategoryOthers ?? "Others",
                        Children =
                        {
                            new OptionItem { Name = MenuLocalization.UISettingsOthersPlaceholder1 ?? "Auto-Save", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 1 },
                            new OptionItem { Name = MenuLocalization.UISettingsOthersPlaceholder2 ?? "Show FPS", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsOthersPlaceholder3 ?? "Debug Mode", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 0 },
                            new OptionItem { Name = MenuLocalization.UISettingsAnalytics ?? "Analytics", Values = new[] { MenuLocalization.UISettingsOff ?? "Off", MenuLocalization.UISettingsOn ?? "On" }, SelectedValueIndex = 0 }
                        }
                    }
                };
            }

            private void BuildFlatList()
            {
                this._flatItems.Clear();
                for (int catIndex = 0; catIndex < this._categories.Count; catIndex++)
                {
                    CategoryItem category = this._categories[catIndex];
                    if (category.IsExpanded && catIndex > 0)
                        this._flatItems.Add(new EmptyItem());

                    this._flatItems.Add(category);

                    if (category.IsExpanded)
                    {
                        this._flatItems.Add(new SeparatorItem { Name = MenuLocalization.UISettingsSeparator ?? "----------------" });
                        foreach (OptionItem option in category.Children)
                            this._flatItems.Add(option);
                        foreach (KeyBindItem keyBind in category.KeyBindChildren)
                            this._flatItems.Add(keyBind);
                        this._flatItems.Add(new EmptyItem());
                    }
                }
            }

            private int FindNextSelectableIndex(int fromIndex, int direction)
            {
                int index = fromIndex + direction;
                int iterations = 0;
                int maxIterations = this._flatItems.Count;

                while (iterations < maxIterations)
                {
                    if (index < 0) index = this._flatItems.Count - 1;
                    else if (index >= this._flatItems.Count) index = 0;
                    if (this._flatItems[index].IsSelectable) return index;
                    index += direction;
                    iterations++;
                }
                return fromIndex;
            }

            private void NavigateUp()
            {
                int totalItems = this._flatItems.Count;
                if (totalItems == 0) return;

                int oldIndex = this._selectedIndex;
                int newIndex = FindNextSelectableIndex(this._selectedIndex, -1);

                if (newIndex != oldIndex)
                {
                    bool wrapped = newIndex > oldIndex;
                    this._selectedIndex = newIndex;
                    if (wrapped)
                        this._scrollOffset = newIndex;
                    else if (this._selectedIndex < this._scrollOffset)
                        this._scrollOffset = this._selectedIndex;
                }
            }

            private void NavigateDown()
            {
                int totalItems = this._flatItems.Count;
                if (totalItems == 0) return;

                int oldIndex = this._selectedIndex;
                int newIndex = FindNextSelectableIndex(this._selectedIndex, 1);

                if (newIndex != oldIndex)
                {
                    bool wrapped = newIndex < oldIndex;
                    this._selectedIndex = newIndex;
                    if (wrapped)
                        this._scrollOffset = newIndex - VISIBLE_ROWS + 1;
                    else if (this._selectedIndex >= this._scrollOffset + VISIBLE_ROWS)
                        this._scrollOffset = this._selectedIndex - VISIBLE_ROWS + 1;
                }
            }

            private void ToggleCategory()
            {
                if (this._selectedIndex < 0 || this._selectedIndex >= this._flatItems.Count)
                    return;

                if (this._flatItems[this._selectedIndex] is CategoryItem category)
                {
                    bool wasExpanded = category.IsExpanded;
                    if (!wasExpanded)
                    {
                        foreach (CategoryItem cat in this._categories)
                            cat.IsExpanded = false;
                    }
                    category.IsExpanded = !wasExpanded;
                    BuildFlatList();

                    for (int i = 0; i < this._flatItems.Count; i++)
                    {
                        if (this._flatItems[i] == category)
                        {
                            this._selectedIndex = i;
                            break;
                        }
                    }

                    if (category.IsExpanded)
                        this._scrollOffset = this._selectedIndex;
                }
            }

            private void CycleValue(int rowIndex, int direction)
            {
                int totalItems = this._flatItems.Count;
                if (totalItems == 0) return;

                int rawIndex = this._scrollOffset + rowIndex;
                int itemIndex = ((rawIndex % totalItems) + totalItems) % totalItems;

                if (this._flatItems[itemIndex] is OptionItem option && option.Values.Length > 0)
                {
                    option.SelectedValueIndex += direction;
                    if (option.SelectedValueIndex < 0)
                        option.SelectedValueIndex = option.Values.Length - 1;
                    else if (option.SelectedValueIndex >= option.Values.Length)
                        option.SelectedValueIndex = 0;
                }
            }

            private void OnRowClick(int rowIndex)
            {
                int totalItems = this._flatItems.Count;
                if (totalItems == 0) return;

                int rawIndex = this._scrollOffset + rowIndex;
                int itemIndex = ((rawIndex % totalItems) + totalItems) % totalItems;
                this._selectedIndex = itemIndex;

                if (this._flatItems[itemIndex] is CategoryItem)
                    ToggleCategory();
                else if (this._flatItems[itemIndex] is KeyBindItem keyBind)
                    StartKeyBindListening(keyBind);
            }

            private void StartKeyBindListening(KeyBindItem keyBind)
            {
                this._isListeningForKey = true;
                this._listeningKeyBind = keyBind;
            }

            private void CycleValueForSelected(int direction)
            {
                if (this._selectedIndex < 0 || this._selectedIndex >= this._flatItems.Count)
                    return;

                if (this._flatItems[this._selectedIndex] is OptionItem option && option.Values.Length > 0)
                {
                    option.SelectedValueIndex += direction;
                    if (option.SelectedValueIndex < 0)
                        option.SelectedValueIndex = option.Values.Length - 1;
                    else if (option.SelectedValueIndex >= option.Values.Length)
                        option.SelectedValueIndex = 0;
                }
            }

            private Keys? GetAnyPressedKey()
            {
                Keys[] keysToCheck = (Keys[])Enum.GetValues(typeof(Keys));
                foreach (Keys key in keysToCheck)
                {
                    if (key == Keys.None) continue;
                    if (GameStates.KeyInput.OnPress(key))
                        return key;
                }
                return null;
            }

            private void OnApplyClicked()
            {
                SyncToSettings();
                GlobalSettings.Instance.CopyFrom(this.PendingSettings);
                GlobalSettings.SaveInstance();
            }

            private void OnResetClicked()
            {
                // Reset pending settings to default values, update UI, and save to file
                this.PendingSettings = new GlobalSettings();
                SyncFromSettings();
                GlobalSettings.Instance.CopyFrom(this.PendingSettings);
                GlobalSettings.SaveInstance();
            }

            /// <summary>
            /// Syncs UI option values from PendingSettings.
            /// Call this after setting PendingSettings or after reset.
            /// </summary>
            public void SyncFromSettings()
            {
                GlobalSettings s = this.PendingSettings;

                // General (category 0)
                this._categories[0].Children[0].SelectedValueIndex = s.LanguageIndex;
                this._categories[0].Children[1].SelectedValueIndex = s.TutorialEnabled ? 1 : 0;
                this._categories[0].Children[2].SelectedValueIndex = s.TooltipsEnabled ? 1 : 0;

                // Audio (category 1)
                this._categories[1].Children[0].SelectedValueIndex = s.MasterVolumeIndex;
                this._categories[1].Children[1].SelectedValueIndex = s.MusicVolumeIndex;
                this._categories[1].Children[2].SelectedValueIndex = s.SfxVolumeIndex;
                this._categories[1].Children[3].SelectedValueIndex = s.AmbientVolumeIndex;
                this._categories[1].Children[4].SelectedValueIndex = s.VoiceVolumeIndex;

                // Video (category 2)
                this._categories[2].Children[0].SelectedValueIndex = s.Fullscreen ? 1 : 0;
                this._categories[2].Children[1].SelectedValueIndex = s.ResolutionIndex;
                this._categories[2].Children[2].SelectedValueIndex = s.VSyncEnabled ? 1 : 0;
                this._categories[2].Children[3].SelectedValueIndex = s.AntiAliasingIndex;
                this._categories[2].Children[4].SelectedValueIndex = s.ShadowQualityIndex;
                this._categories[2].Children[5].SelectedValueIndex = s.DrawDistanceIndex;

                // Controls (category 3)
                this._categories[3].Children[0].SelectedValueIndex = s.MouseSensitivityIndex;
                this._categories[3].Children[1].SelectedValueIndex = s.InvertYAxis ? 1 : 0;
                this._categories[3].Children[2].SelectedValueIndex = s.VibrationEnabled ? 1 : 0;

                // Keyboard (category 4)
                this._categories[4].KeyBindChildren[0].BoundKey = s.MoveUpKey;
                this._categories[4].KeyBindChildren[1].BoundKey = s.MoveDownKey;
                this._categories[4].KeyBindChildren[2].BoundKey = s.MoveLeftKey;
                this._categories[4].KeyBindChildren[3].BoundKey = s.MoveRightKey;
                this._categories[4].KeyBindChildren[4].BoundKey = s.JumpKey;
                this._categories[4].KeyBindChildren[5].BoundKey = s.InteractKey;

                // Gameplay (category 5)
                this._categories[5].Children[0].SelectedValueIndex = s.CameraShakeEnabled ? 1 : 0;
                this._categories[5].Children[1].SelectedValueIndex = s.ScreenFlashEnabled ? 1 : 0;
                this._categories[5].Children[2].SelectedValueIndex = s.HudScaleIndex;

                // Accessibility (category 6)
                this._categories[6].Children[0].SelectedValueIndex = s.ColorblindModeIndex;
                this._categories[6].Children[1].SelectedValueIndex = s.SubtitlesEnabled ? 1 : 0;
                this._categories[6].Children[2].SelectedValueIndex = s.TextSizeIndex;

                // Others (category 7)
                this._categories[7].Children[0].SelectedValueIndex = s.AutoSaveEnabled ? 1 : 0;
                this._categories[7].Children[1].SelectedValueIndex = s.ShowFpsEnabled ? 1 : 0;
                this._categories[7].Children[2].SelectedValueIndex = s.DebugModeEnabled ? 1 : 0;
                this._categories[7].Children[3].SelectedValueIndex = s.AnalyticsEnabled ? 1 : 0;
            }

            /// <summary>
            /// Syncs UI option values to PendingSettings.
            /// Call this before saving settings.
            /// </summary>
            public void SyncToSettings()
            {
                GlobalSettings s = this.PendingSettings;

                // General (category 0)
                s.LanguageIndex = this._categories[0].Children[0].SelectedValueIndex;
                s.TutorialEnabled = this._categories[0].Children[1].SelectedValueIndex == 1;
                s.TooltipsEnabled = this._categories[0].Children[2].SelectedValueIndex == 1;

                // Audio (category 1)
                s.MasterVolumeIndex = this._categories[1].Children[0].SelectedValueIndex;
                s.MusicVolumeIndex = this._categories[1].Children[1].SelectedValueIndex;
                s.SfxVolumeIndex = this._categories[1].Children[2].SelectedValueIndex;
                s.AmbientVolumeIndex = this._categories[1].Children[3].SelectedValueIndex;
                s.VoiceVolumeIndex = this._categories[1].Children[4].SelectedValueIndex;

                // Video (category 2)
                s.Fullscreen = this._categories[2].Children[0].SelectedValueIndex == 1;
                s.ResolutionIndex = this._categories[2].Children[1].SelectedValueIndex;
                s.VSyncEnabled = this._categories[2].Children[2].SelectedValueIndex == 1;
                s.AntiAliasingIndex = this._categories[2].Children[3].SelectedValueIndex;
                s.ShadowQualityIndex = this._categories[2].Children[4].SelectedValueIndex;
                s.DrawDistanceIndex = this._categories[2].Children[5].SelectedValueIndex;

                // Controls (category 3)
                s.MouseSensitivityIndex = this._categories[3].Children[0].SelectedValueIndex;
                s.InvertYAxis = this._categories[3].Children[1].SelectedValueIndex == 1;
                s.VibrationEnabled = this._categories[3].Children[2].SelectedValueIndex == 1;

                // Keyboard (category 4)
                s.MoveUpKey = this._categories[4].KeyBindChildren[0].BoundKey;
                s.MoveDownKey = this._categories[4].KeyBindChildren[1].BoundKey;
                s.MoveLeftKey = this._categories[4].KeyBindChildren[2].BoundKey;
                s.MoveRightKey = this._categories[4].KeyBindChildren[3].BoundKey;
                s.JumpKey = this._categories[4].KeyBindChildren[4].BoundKey;
                s.InteractKey = this._categories[4].KeyBindChildren[5].BoundKey;

                // Gameplay (category 5)
                s.CameraShakeEnabled = this._categories[5].Children[0].SelectedValueIndex == 1;
                s.ScreenFlashEnabled = this._categories[5].Children[1].SelectedValueIndex == 1;
                s.HudScaleIndex = this._categories[5].Children[2].SelectedValueIndex;

                // Accessibility (category 6)
                s.ColorblindModeIndex = this._categories[6].Children[0].SelectedValueIndex;
                s.SubtitlesEnabled = this._categories[6].Children[1].SelectedValueIndex == 1;
                s.TextSizeIndex = this._categories[6].Children[2].SelectedValueIndex;

                // Others (category 7)
                s.AutoSaveEnabled = this._categories[7].Children[0].SelectedValueIndex == 1;
                s.ShowFpsEnabled = this._categories[7].Children[1].SelectedValueIndex == 1;
                s.DebugModeEnabled = this._categories[7].Children[2].SelectedValueIndex == 1;
                s.AnalyticsEnabled = this._categories[7].Children[3].SelectedValueIndex == 1;
            }

            public override void Update(IFrameEventArgs args)
            {
                // Handle slide-out animation
                if (this._slidingOut)
                {
                    float step = args.TimeElapsed * 0.25f; // Faster during slide-out
                    this._slideProgress = Lerp(this._slideProgress, 0f, step);
                    UpdateSlidePositions();
                    UpdateRowDisplaysDirect(); // Direct positioning during slide-out (no Lerp)
                    if (this._slideProgress < 0.01f)
                        this.InstanceDestroy(args);
                    return;
                }

                // Handle key binding listening mode
                if (this._isListeningForKey && this._listeningKeyBind != null)
                {
                    if (GameStates.KeyInput.OnPress(Keys.Escape))
                    {
                        this._isListeningForKey = false;
                        this._listeningKeyBind = null;
                        return;
                    }
                    if (MouseSystem.IsLeftClick())
                    {
                        this._listeningKeyBind.BoundKey = MOUSE_LEFT_KEY;
                        this._isListeningForKey = false;
                        this._listeningKeyBind = null;
                        return;
                    }
                    if (MouseSystem.IsRightClick())
                    {
                        this._listeningKeyBind.BoundKey = MOUSE_RIGHT_KEY;
                        this._isListeningForKey = false;
                        this._listeningKeyBind = null;
                        return;
                    }
                    if (MouseSystem.IsMiddleClick())
                    {
                        this._listeningKeyBind.BoundKey = MOUSE_MIDDLE_KEY;
                        this._isListeningForKey = false;
                        this._listeningKeyBind = null;
                        return;
                    }
                    Keys? pressedKey = GetAnyPressedKey();
                    if (pressedKey.HasValue)
                    {
                        this._listeningKeyBind.BoundKey = pressedKey.Value;
                        this._isListeningForKey = false;
                        this._listeningKeyBind = null;
                        return;
                    }
                    float stepListen = args.TimeElapsed * 0.15f;
                    this._slideProgress = Lerp(this._slideProgress, 1f, stepListen);
                    UpdateSlidePositions();
                    UpdateRowDisplays(stepListen);
                    return;
                }

                // Process pending actions
                if (this._pendingRowClick >= 0)
                {
                    OnRowClick(this._pendingRowClick);
                    this._pendingRowClick = -1;
                }
                if (this._pendingNavigate != 0)
                {
                    if (this._pendingNavigate < 0) NavigateUp();
                    else NavigateDown();
                    this._pendingNavigate = 0;
                }
                if (this._pendingToggle)
                {
                    if (this._flatItems[this._selectedIndex] is CategoryItem)
                        ToggleCategory();
                    else if (this._flatItems[this._selectedIndex] is KeyBindItem keyBind)
                        StartKeyBindListening(keyBind);
                    this._pendingToggle = false;
                }

                float step2 = args.TimeElapsed * 0.15f;
                this._slideProgress = Lerp(this._slideProgress, 1f, step2);

                // Handle keyboard input
                if (GameStates.KeyInput.OnPress(Keys.Up)) this._pendingNavigate = -1;
                if (GameStates.KeyInput.OnPress(Keys.Down)) this._pendingNavigate = 1;
                if (GameStates.KeyInput.OnPress(Keys.Enter)) this._pendingToggle = true;
                if (GameStates.KeyInput.OnPress(Keys.Left)) CycleValueForSelected(-1);
                if (GameStates.KeyInput.OnPress(Keys.Right)) CycleValueForSelected(1);
                if (GameStates.KeyInput.OnPress(Keys.Escape)) this.MoveBack(args);
                if (GameStates.KeyInput.OnPress(Keys.Space)) OnApplyClicked();
                if (GameStates.KeyInput.OnPress(Keys.Delete)) OnResetClicked();

                UpdateSlidePositions();
                UpdateRowDisplays(step2);
            }

            private void UpdateSlidePositions()
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                // Use larger offset during slide-out to ensure elements go fully off screen
                float offsetMultiplier = this._slidingOut ? 0.75f : 0.375f;
                float offsetX = (1f - this._slideProgress) * resolution.X * offsetMultiplier;

                // Calculate scale factor based on resolution
                this._scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Apply scale to title
                this._title.Scale = 1f * this._scaleFactor;
                this._title.Centre = new vec2(resolution.X * TITLE_X_PCT + offsetX, resolution.Y * 0.105f);

                // Apply scale to navigation buttons
                this._upButton.Scale = 0.65f * this._scaleFactor;
                this._upButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.35f);
                this._downButton.Scale = 0.65f * this._scaleFactor;
                this._downButton.Centre = new vec2(resolution.X * NAV_BUTTON_X_PCT + offsetX, resolution.Y * 0.63f);

                // Apply scale to toolbar buttons
                float toolbarY = resolution.Y * 0.885f;
                this._backButton.Scale = 0.85f * this._scaleFactor;
                this._backButton.Centre = new vec2(resolution.X * BACK_X_PCT + offsetX, toolbarY);
                this._applyButton.Scale = 0.85f * this._scaleFactor;
                this._applyButton.Centre = new vec2(resolution.X * APPLY_X_PCT + offsetX, toolbarY);
                this._resetButton.Scale = 0.85f * this._scaleFactor;
                this._resetButton.Centre = new vec2(resolution.X * RESET_X_PCT + offsetX, toolbarY);
            }

            private void UpdateRowDisplays(float step)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                int totalItems = this._flatItems.Count;
                float offsetX = (1f - this._slideProgress) * resolution.X * 0.375f;

                for (int i = 0; i < VISIBLE_ROWS; i++)
                {
                    int rawIndex = this._scrollOffset + i;
                    int itemIndex = totalItems > 0 ? ((rawIndex % totalItems) + totalItems) % totalItems : -1;

                    float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                    float y = resolution.Y * yPercent;
                    float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);

                    if (itemIndex < 0 || totalItems == 0)
                    {
                        this._rowLabels[i].Text = string.Empty;
                        this._valueLabels[i].Text = string.Empty;
                        this._leftButtons[i].Text = string.Empty;
                        this._rightButtons[i].Text = string.Empty;
                        continue;
                    }

                    SettingsItem item = this._flatItems[itemIndex];
                    bool isSelected = itemIndex == this._selectedIndex;

                    if (item is CategoryItem category)
                    {
                        this._rowLabels[i].Text = category.Name;
                        this._rowLabels[i].MouseOffTextColor = isSelected ? col.Gold : col.White;
                        this._rowLabels[i].InteractEnabled = true;
                        float categoryScale = (category.IsExpanded ? 0.85f : 0.65f) * this._scaleFactor;
                        this._rowLabels[i].Scale = categoryScale;

                        vec2 textSize = this._rowLabels[i].Font.MeasureString(category.Name) * categoryScale;
                        this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                        float leftAlignedCenterX = resolution.X * RIGHT_AREA_START_PCT + 40f * this._scaleFactor + textSize.X * 0.5f;
                        this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(leftAlignedCenterX + offsetX, y), step * (0.5f + staggerFactor));

                        this._valueLabels[i].Text = string.Empty;
                        this._leftButtons[i].Text = string.Empty;
                        this._rightButtons[i].Text = string.Empty;
                    }
                    else if (item is OptionItem option)
                    {
                        float optionScale = 0.65f * this._scaleFactor;

                        this._rowLabels[i].Text = option.Name;
                        this._rowLabels[i].MouseOffTextColor = isSelected ? col.Gold : col.White;
                        this._rowLabels[i].InteractEnabled = true;
                        this._rowLabels[i].Scale = optionScale;

                        vec2 textSize = this._rowLabels[i].Font.MeasureString(option.Name) * optionScale;
                        this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                        float rightAlignedCenterX = resolution.X * OPTION_NAME_X_PCT - textSize.X * 0.5f;
                        this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(rightAlignedCenterX + offsetX, y), step * (0.5f + staggerFactor));

                        this._valueLabels[i].Text = option.CurrentValue;
                        this._valueLabels[i].Color = isSelected ? col.Gold : col.White;
                        this._valueLabels[i].Scale = optionScale;
                        vec2 valueSize = this._valueLabels[i].Font.MeasureString(option.CurrentValue) * optionScale;
                        this._valueLabels[i].Anchor = new vec2(valueSize.X * 0.5f, valueSize.Y * 0.5f);
                        this._valueLabels[i].Centre = vec2.Lerp(this._valueLabels[i].Centre, new vec2(resolution.X * VALUE_CENTER_X_PCT + offsetX, y), step * (0.5f + staggerFactor));

                        this._leftButtons[i].Text = MenuLocalization.UISettingsValueLeft ?? "<";
                        this._leftButtons[i].Scale = optionScale;
                        this._leftButtons[i].Centre = vec2.Lerp(this._leftButtons[i].Centre, new vec2(resolution.X * VALUE_LEFT_X_PCT + offsetX, y), step * (0.5f + staggerFactor));

                        this._rightButtons[i].Text = MenuLocalization.UISettingsValueRight ?? ">";
                        this._rightButtons[i].Scale = optionScale;
                        this._rightButtons[i].Centre = vec2.Lerp(this._rightButtons[i].Centre, new vec2(resolution.X * VALUE_RIGHT_X_PCT + offsetX, y), step * (0.5f + staggerFactor));
                    }
                    else if (item is KeyBindItem keyBind)
                    {
                        float keyBindScale = 0.65f * this._scaleFactor;

                        this._rowLabels[i].Text = keyBind.Name;
                        bool isListening = this._isListeningForKey && this._listeningKeyBind == keyBind;
                        this._rowLabels[i].MouseOffTextColor = isListening ? col.Gold : (isSelected ? col.Gold : col.White);
                        this._rowLabels[i].InteractEnabled = true;
                        this._rowLabels[i].Scale = keyBindScale;

                        vec2 textSize = this._rowLabels[i].Font.MeasureString(keyBind.Name) * keyBindScale;
                        this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                        float rightAlignedCenterX = resolution.X * OPTION_NAME_X_PCT - textSize.X * 0.5f;
                        this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(rightAlignedCenterX + offsetX, y), step * (0.5f + staggerFactor));

                        string displayValue = isListening ? (MenuLocalization.UISettingsPressAnyKey ?? "Press any key...") : keyBind.CurrentValue;
                        this._valueLabels[i].Text = displayValue;
                        this._valueLabels[i].Color = isListening ? col.Gold : (isSelected ? col.Gold : col.White);
                        this._valueLabels[i].Scale = keyBindScale;
                        vec2 valueSize = this._valueLabels[i].Font.MeasureString(displayValue) * keyBindScale;
                        this._valueLabels[i].Anchor = new vec2(valueSize.X * 0.5f, valueSize.Y * 0.5f);
                        this._valueLabels[i].Centre = vec2.Lerp(this._valueLabels[i].Centre, new vec2(resolution.X * VALUE_CENTER_X_PCT + offsetX, y), step * (0.5f + staggerFactor));

                        this._leftButtons[i].Text = string.Empty;
                        this._rightButtons[i].Text = string.Empty;
                    }
                    else if (item is SeparatorItem separator)
                    {
                        float separatorScale = 0.65f * this._scaleFactor;

                        this._rowLabels[i].Text = separator.Name;
                        this._rowLabels[i].MouseOffTextColor = col.White;
                        this._rowLabels[i].InteractEnabled = false;
                        this._rowLabels[i].Scale = separatorScale;

                        vec2 textSize = this._rowLabels[i].Font.MeasureString(separator.Name) * separatorScale;
                        this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                        float leftAlignedCenterX = resolution.X * RIGHT_AREA_START_PCT + 40f * this._scaleFactor + textSize.X * 0.5f;
                        this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(leftAlignedCenterX + offsetX, y), step * (0.5f + staggerFactor));

                        this._valueLabels[i].Text = string.Empty;
                        this._leftButtons[i].Text = string.Empty;
                        this._rightButtons[i].Text = string.Empty;
                    }
                    else
                    {
                        this._rowLabels[i].Text = string.Empty;
                        this._rowLabels[i].InteractEnabled = false;
                        this._valueLabels[i].Text = string.Empty;
                        this._leftButtons[i].Text = string.Empty;
                        this._rightButtons[i].Text = string.Empty;
                        this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(resolution.X * CENTER_X_PCT + offsetX, y), step * (0.5f + staggerFactor));
                    }
                }
            }

            /// <summary>
            /// Direct positioning for slide-out animation (no Lerp, immediate positioning).
            /// </summary>
            private void UpdateRowDisplaysDirect()
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);
                int totalItems = this._flatItems.Count;
                float offsetX = (1f - this._slideProgress) * resolution.X * 0.75f; // Slide fully off screen

                for (int i = 0; i < VISIBLE_ROWS; i++)
                {
                    int rawIndex = this._scrollOffset + i;
                    int itemIndex = totalItems > 0 ? ((rawIndex % totalItems) + totalItems) % totalItems : -1;

                    float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                    float y = resolution.Y * yPercent;

                    if (itemIndex < 0 || totalItems == 0)
                    {
                        continue;
                    }

                    SettingsItem item = this._flatItems[itemIndex];

                    if (item is CategoryItem category)
                    {
                        float categoryScale = (category.IsExpanded ? 0.85f : 0.65f) * this._scaleFactor;
                        vec2 textSize = this._rowLabels[i].Font.MeasureString(category.Name) * categoryScale;
                        float leftAlignedCenterX = resolution.X * RIGHT_AREA_START_PCT + 40f * this._scaleFactor + textSize.X * 0.5f;
                        this._rowLabels[i].Centre = new vec2(leftAlignedCenterX + offsetX, y);
                    }
                    else if (item is OptionItem option)
                    {
                        float optionScale = 0.65f * this._scaleFactor;
                        vec2 textSize = this._rowLabels[i].Font.MeasureString(option.Name) * optionScale;
                        float rightAlignedCenterX = resolution.X * OPTION_NAME_X_PCT - textSize.X * 0.5f;
                        this._rowLabels[i].Centre = new vec2(rightAlignedCenterX + offsetX, y);
                        this._valueLabels[i].Centre = new vec2(resolution.X * VALUE_CENTER_X_PCT + offsetX, y);
                        this._leftButtons[i].Centre = new vec2(resolution.X * VALUE_LEFT_X_PCT + offsetX, y);
                        this._rightButtons[i].Centre = new vec2(resolution.X * VALUE_RIGHT_X_PCT + offsetX, y);
                    }
                    else if (item is KeyBindItem keyBind)
                    {
                        float keyBindScale = 0.65f * this._scaleFactor;
                        vec2 textSize = this._rowLabels[i].Font.MeasureString(keyBind.Name) * keyBindScale;
                        float rightAlignedCenterX = resolution.X * OPTION_NAME_X_PCT - textSize.X * 0.5f;
                        this._rowLabels[i].Centre = new vec2(rightAlignedCenterX + offsetX, y);
                        this._valueLabels[i].Centre = new vec2(resolution.X * VALUE_CENTER_X_PCT + offsetX, y);
                    }
                    else if (item is SeparatorItem separator)
                    {
                        float separatorScale = 0.65f * this._scaleFactor;
                        vec2 textSize = this._rowLabels[i].Font.MeasureString(separator.Name) * separatorScale;
                        float leftAlignedCenterX = resolution.X * RIGHT_AREA_START_PCT + 40f * this._scaleFactor + textSize.X * 0.5f;
                        this._rowLabels[i].Centre = new vec2(leftAlignedCenterX + offsetX, y);
                    }
                    else
                    {
                        this._rowLabels[i].Centre = new vec2(resolution.X * CENTER_X_PCT + offsetX, y);
                    }
                }
            }

            public override void Activate(IEscapePageActivateArgs args)
            {
                // Initialize pending settings from global settings
                this.PendingSettings = GlobalSettings.Instance.Clone();
                SyncFromSettings();
            }

            public override void MoveBack(IFrameEventArgs args)
            {
                this._slidingOut = true;
            }
        }
    }
}
