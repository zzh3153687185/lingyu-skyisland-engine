using System;
using System.Collections.Generic;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    /// <summary>
    /// Settings panel that slides in from the right of the UIScene.
    /// Takes up right 75% of the screen width with mirror on the left 25%.
    /// Features a two-level expandable structure with categories and options.
    /// </summary>
    private class SettingsPanel : GameObject<UISceneData>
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

        private BackgroundRightOverlay _backgroundOverlay = null!;
        private TextEntity<UISceneData> _title = null!;

        // Category data
        private List<CategoryItem> _categories = null!;
        private List<SettingsItem> _flatItems = new();

        // Row display elements (8 visible rows)
        private LightTextButton<UISceneData>[] _rowLabels = null!;
        private LightTextButton<UISceneData>[] _leftButtons = null!;
        private TextEntity<UISceneData>[] _valueLabels = null!;
        private LightTextButton<UISceneData>[] _rightButtons = null!;

        // Navigation buttons
        private LightTextButton<UISceneData> _upButton = null!;
        private LightTextButton<UISceneData> _downButton = null!;

        // Toolbar buttons
        private LightTextButton<UISceneData> _backButton = null!;
        private LightTextButton<UISceneData> _applyButton = null!;
        private LightTextButton<UISceneData> _resetButton = null!;

        // Navigation state
        private int _selectedIndex = 0;
        private int _scrollOffset = 0;

        // Key binding listening mode
        private bool _isListeningForKey = false;
        private KeyBindItem? _listeningKeyBind = null;

        // Pending actions - processed at start of Update to avoid conflicts
        private int _pendingRowClick = -1;
        private int _pendingNavigate = 0; // -1 = up, 1 = down, 0 = none
        private bool _pendingToggle = false;
        private int _pendingKeyBindClick = -1;

        private float _slideProgress = 0f;

        #endregion

        #region Properties and Events

        public GlobalSettings PendingSettings { get; set; } = null!;
        public bool MarkedForDestruction { get; set; } = false;

        public event GameEventHandler<IGameEventArgs>? BackClicked;
        public event GameEventHandler<IGameEventArgs>? ApplyClicked;
        public event GameEventHandler<IGameEventArgs>? ResetClicked;

        #endregion

        #region Layout Constants

        private const float NAV_BUTTON_X = 220f;
        private const float TITLE_X = 760f;
        private const float CENTER_X = 500f; // Center of content area (200-800), also middle split point
        private const float OPTION_NAME_X = 480f; // Right-aligned option names (left half)
        private const float VALUE_LEFT_X = 540f; // Fixed position for < button (right half)
        private const float VALUE_CENTER_X = 650f; // Fixed position for value text (right half)
        private const float VALUE_RIGHT_X = 760f; // Fixed position for > button (right half)
        private const float RESET_X = 300f;
        private const float APPLY_X = 500f;
        private const float BACK_X = 700f;
        private const Keys MOUSE_LEFT_KEY = (Keys)1001;
        private const Keys MOUSE_RIGHT_KEY = (Keys)1002;
        private const Keys MOUSE_MIDDLE_KEY = (Keys)1003;

        #endregion

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            ISurface surface = this.SceneData.SurfaceManager.Default;

            // Create background overlay
            this._backgroundOverlay = new BackgroundRightOverlay(RIGHT_AREA_WIDTH * 1.0f / SCREEN_WIDTH)
            {
                Surface = surface
            };
            this.AddInstance(this._backgroundOverlay);

            // Title
            string titleText = MenuLocalization.UISettingsTitle ?? "Setting";
            this._title = new TextEntity<UISceneData>(titleText)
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

            // Initialize categories with their options
            InitializeCategories();

            // Build the flat list from categories
            BuildFlatList();

            // Create row display elements
            this._rowLabels = new LightTextButton<UISceneData>[VISIBLE_ROWS];
            this._leftButtons = new LightTextButton<UISceneData>[VISIBLE_ROWS];
            this._valueLabels = new TextEntity<UISceneData>[VISIBLE_ROWS];
            this._rightButtons = new LightTextButton<UISceneData>[VISIBLE_ROWS];

            for (int i = 0; i < VISIBLE_ROWS; i++)
            {
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float y = SCREEN_HEIGHT * yPercent;

                // Row label (option name or category) - clickable
                int rowIndex = i;
                this._rowLabels[i] = new LightTextButton<UISceneData>(string.Empty)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, y),
                    Scale = 0.85f
                };
                this._rowLabels[i].LeftClick += (_, _) => this._pendingRowClick = rowIndex;
                this.AddInstance(this._rowLabels[i]);

                // Left button (<) for value cycling
                this._leftButtons[i] = new LightTextButton<UISceneData>(string.Empty)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, y),
                    Scale = 0.85f
                };
                this._leftButtons[i].LeftClick += (_, _) => CycleValue(rowIndex, -1);
                this.AddInstance(this._leftButtons[i]);

                // Value label (center, shows current value)
                this._valueLabels[i] = new TextEntity<UISceneData>(string.Empty)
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

                // Right button (>) for value cycling
                this._rightButtons[i] = new LightTextButton<UISceneData>(string.Empty)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, y),
                    Scale = 0.85f
                };
                this._rightButtons[i].LeftClick += (_, _) => CycleValue(rowIndex, 1);
                this.AddInstance(this._rightButtons[i]);
            }

            // Navigation buttons (up/down only)
            this._upButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsNavUp ?? "^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.35f),
                Scale = 0.65f
            };
            this._upButton.LeftClick += (_, _) => this._pendingNavigate = -1;
            this.AddInstance(this._upButton);

            this._downButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsNavDown ?? "v")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.63f),
                Scale = 0.65f
            };
            this._downButton.LeftClick += (_, _) => this._pendingNavigate = 1;
            this.AddInstance(this._downButton);

            // Toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            this._resetButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsReset ?? "Reset")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._resetButton.LeftClick += (sender, args) => ResetClicked?.Invoke(this, args);
            this.AddInstance(this._resetButton);

            this._applyButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsApply ?? "Apply")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._applyButton.LeftClick += (sender, args) => ApplyClicked?.Invoke(this, args);
            this.AddInstance(this._applyButton);

            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._backButton.LeftClick += (sender, args) => BackClicked?.Invoke(this, args);
            this.AddInstance(this._backButton);

            // Set initial selection to first selectable item
            this._selectedIndex = FindNextSelectableIndex(-1, 1);
        }

        private void InitializeCategories()
        {
            this._categories = new List<CategoryItem>
            {
                // General category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryGeneral ?? "General",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsLanguage ?? "Language",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsLanguageEnglish ?? "English",
                                MenuLocalization.UISettingsLanguageChinese ?? "Simplified Chinese"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsTutorial ?? "Tutorial",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsTooltips ?? "Tooltips",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        }
                    }
                },
                // Audio category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryAudio ?? "Audio",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsAudioPlaceholder1 ?? "Master Volume",
                            Values = new[] { "0%", "25%", "50%", "75%", "100%" },
                            SelectedValueIndex = 4
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsAudioPlaceholder2 ?? "Music Volume",
                            Values = new[] { "0%", "25%", "50%", "75%", "100%" },
                            SelectedValueIndex = 4
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsAudioPlaceholder3 ?? "SFX Volume",
                            Values = new[] { "0%", "25%", "50%", "75%", "100%" },
                            SelectedValueIndex = 4
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsAmbientVolume ?? "Ambient Volume",
                            Values = new[] { "0%", "25%", "50%", "75%", "100%" },
                            SelectedValueIndex = 4
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsVoiceVolume ?? "Voice Volume",
                            Values = new[] { "0%", "25%", "50%", "75%", "100%" },
                            SelectedValueIndex = 4
                        }
                    }
                },
                // Video category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryVideo ?? "Video",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsFullscreen ?? "Fullscreen",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsVideoPlaceholder1 ?? "Resolution",
                            Values = new[] { "800x480", "1280x720", "1920x1080", "2560x1440" },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsVideoPlaceholder2 ?? "VSync",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsVideoPlaceholder3 ?? "Anti-Aliasing",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                "2x", "4x", "8x"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsShadowQuality ?? "Shadow Quality",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsQualityLow ?? "Low",
                                MenuLocalization.UISettingsQualityMedium ?? "Medium",
                                MenuLocalization.UISettingsQualityHigh ?? "High",
                                MenuLocalization.UISettingsQualityUltra ?? "Ultra"
                            },
                            SelectedValueIndex = 2
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsDrawDistance ?? "Draw Distance",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsDistanceNear ?? "Near",
                                MenuLocalization.UISettingsQualityMedium ?? "Medium",
                                MenuLocalization.UISettingsDistanceFar ?? "Far",
                                MenuLocalization.UISettingsQualityUltra ?? "Ultra"
                            },
                            SelectedValueIndex = 1
                        }
                    }
                },
                // Controls category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryControls ?? "Controls",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsMouseSensitivity ?? "Mouse Sensitivity",
                            Values = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" },
                            SelectedValueIndex = 4
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsInvertYAxis ?? "Invert Y-Axis",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsVibration ?? "Vibration",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        }
                    }
                },
                // Keyboard category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryKeyboard ?? "Keyboard",
                    KeyBindChildren =
                    {
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsKeyboardPlaceholder1 ?? "Move Up",
                            BoundKey = Keys.W
                        },
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsKeyboardPlaceholder2 ?? "Move Down",
                            BoundKey = Keys.S
                        },
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsKeyboardPlaceholder3 ?? "Move Left",
                            BoundKey = Keys.A
                        },
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsMoveRight ?? "Move Right",
                            BoundKey = Keys.D
                        },
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsJump ?? "Jump",
                            BoundKey = Keys.Space
                        },
                        new KeyBindItem
                        {
                            Name = MenuLocalization.UISettingsInteract ?? "Interact",
                            BoundKey = Keys.E
                        }
                    }
                },
                // Gameplay category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryGameplay ?? "Gameplay",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsCameraShake ?? "Camera Shake",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsScreenFlash ?? "Screen Flash",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsHUDScale ?? "HUD Scale",
                            Values = new[] { "75%", "100%", "125%", "150%" },
                            SelectedValueIndex = 1
                        }
                    }
                },
                // Accessibility category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryAccessibility ?? "Accessibility",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsColorblindMode ?? "Colorblind Mode",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsColorblindDeuteranopia ?? "Deuteranopia",
                                MenuLocalization.UISettingsColorblindProtanopia ?? "Protanopia",
                                MenuLocalization.UISettingsColorblindTritanopia ?? "Tritanopia"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsSubtitles ?? "Subtitles",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsTextSize ?? "Text Size",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsTextSizeSmall ?? "Small",
                                MenuLocalization.UISettingsQualityMedium ?? "Medium",
                                MenuLocalization.UISettingsTextSizeLarge ?? "Large"
                            },
                            SelectedValueIndex = 1
                        }
                    }
                },
                // Others category
                new CategoryItem
                {
                    Name = MenuLocalization.UISettingsCategoryOthers ?? "Others",
                    Children =
                    {
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsOthersPlaceholder1 ?? "Auto-Save",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 1
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsOthersPlaceholder2 ?? "Show FPS",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsOthersPlaceholder3 ?? "Debug Mode",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 0
                        },
                        new OptionItem
                        {
                            Name = MenuLocalization.UISettingsAnalytics ?? "Analytics",
                            Values = new[]
                            {
                                MenuLocalization.UISettingsOff ?? "Off",
                                MenuLocalization.UISettingsOn ?? "On"
                            },
                            SelectedValueIndex = 0
                        }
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
                {
                    // Add empty row before expanded category (between it and previous)
                    this._flatItems.Add(new EmptyItem());
                }

                this._flatItems.Add(category);

                if (category.IsExpanded)
                {
                    // Add separator after expanded category header
                    this._flatItems.Add(new SeparatorItem
                    {
                        Name = MenuLocalization.UISettingsSeparator ?? "----------------"
                    });

                    // Add all children (OptionItems)
                    foreach (OptionItem option in category.Children)
                    {
                        this._flatItems.Add(option);
                    }

                    // Add all key bind children (KeyBindItems)
                    foreach (KeyBindItem keyBind in category.KeyBindChildren)
                    {
                        this._flatItems.Add(keyBind);
                    }

                    // Add empty row after expanded category's children (before next category)
                    this._flatItems.Add(new EmptyItem());
                }
                // No empty row when collapsed - categories appear consecutively
            }
        }

        private int FindNextSelectableIndex(int fromIndex, int direction)
        {
            int index = fromIndex + direction;
            int iterations = 0;
            int maxIterations = this._flatItems.Count;

            while (iterations < maxIterations)
            {
                if (index < 0)
                    index = this._flatItems.Count - 1;
                else if (index >= this._flatItems.Count)
                    index = 0;

                if (this._flatItems[index].IsSelectable)
                    return index;

                index += direction;
                iterations++;
            }

            return fromIndex; // No selectable item found, stay in place
        }

        private void NavigateUp()
        {
            int totalItems = this._flatItems.Count;
            if (totalItems == 0) return;

            int oldIndex = this._selectedIndex;
            int newIndex = FindNextSelectableIndex(this._selectedIndex, -1);

            if (newIndex != oldIndex)
            {
                // Check if we wrapped from beginning to end
                bool wrapped = newIndex > oldIndex;

                this._selectedIndex = newIndex;

                if (wrapped)
                {
                    // Wrapped up: last item should appear at top
                    // Scroll so the new selection is at the top of visible area
                    this._scrollOffset = newIndex;
                }
                else
                {
                    // Normal up navigation
                    // If selection moved above visible area, scroll up
                    if (this._selectedIndex < this._scrollOffset)
                    {
                        this._scrollOffset = this._selectedIndex;
                    }
                }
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
                // Check if we wrapped from end to beginning
                bool wrapped = newIndex < oldIndex;

                this._selectedIndex = newIndex;

                if (wrapped)
                {
                    // Wrapped down: first item should appear at bottom
                    // Scroll so the new selection is at the bottom of visible area
                    this._scrollOffset = newIndex - VISIBLE_ROWS + 1;
                    // This will be negative, which is fine - UpdateRowDisplays handles it with modulo
                }
                else
                {
                    // Normal down navigation
                    // If selection moved below visible area, scroll down
                    if (this._selectedIndex >= this._scrollOffset + VISIBLE_ROWS)
                    {
                        this._scrollOffset = this._selectedIndex - VISIBLE_ROWS + 1;
                    }
                }
            }
        }

        private void EnsureSelectionVisible()
        {
            // Simple version: just make sure selection is in visible range
            int totalItems = this._flatItems.Count;
            if (totalItems == 0) return;

            // Normalize selected index
            this._selectedIndex = ((this._selectedIndex % totalItems) + totalItems) % totalItems;

            // If selection is above visible area, scroll up
            if (this._selectedIndex < this._scrollOffset)
            {
                this._scrollOffset = this._selectedIndex;
            }
            // If selection is below visible area, scroll down
            else if (this._selectedIndex >= this._scrollOffset + VISIBLE_ROWS)
            {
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

                // When expanding, close all other categories first
                if (!wasExpanded)
                {
                    foreach (CategoryItem cat in this._categories)
                    {
                        cat.IsExpanded = false;
                    }
                }

                // Toggle the selected category
                category.IsExpanded = !wasExpanded;

                // Rebuild the flat list
                BuildFlatList();

                // Find the category again in the new flat list
                for (int i = 0; i < this._flatItems.Count; i++)
                {
                    if (this._flatItems[i] == category)
                    {
                        this._selectedIndex = i;
                        break;
                    }
                }

                // When expanding, move category to top of view
                if (category.IsExpanded)
                {
                    this._scrollOffset = this._selectedIndex;
                }
                else
                {
                    EnsureSelectionVisible();
                }
            }
        }

        private void CycleValue(int rowIndex, int direction)
        {
            int totalItems = this._flatItems.Count;
            if (totalItems == 0) return;

            // Use cyclic indexing (handles negative scroll offset)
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

            // Calculate which item was clicked (using cyclic indexing)
            int rawIndex = this._scrollOffset + rowIndex;
            int itemIndex = ((rawIndex % totalItems) + totalItems) % totalItems;

            // Select this item
            this._selectedIndex = itemIndex;

            // If it's a category, toggle it
            if (this._flatItems[itemIndex] is CategoryItem)
            {
                ToggleCategory();
            }
            else if (this._flatItems[itemIndex] is KeyBindItem keyBind)
            {
                StartKeyBindListening(keyBind);
            }
        }

        public override void Update(IFrameEventArgs args)
        {
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            // Handle key binding listening mode
            if (this._isListeningForKey && this._listeningKeyBind != null)
            {
                // Check for Escape to cancel listening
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

                // Capture any key press
                Keys? pressedKey = GetAnyPressedKey();
                if (pressedKey.HasValue)
                {
                    this._listeningKeyBind.BoundKey = pressedKey.Value;
                    this._isListeningForKey = false;
                    this._listeningKeyBind = null;
                    return;
                }

                // Skip normal input handling while listening
                float stepListen = args.TimeElapsed * 0.15f;
                this._slideProgress = Lerp(this._slideProgress, 1f, stepListen);
                this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, stepListen);
                UpdateRowDisplays(stepListen);
                return;
            }

            // Process pending actions first (from button clicks in previous frame)
            if (this._pendingRowClick >= 0)
            {
                OnRowClick(this._pendingRowClick);
                this._pendingRowClick = -1;
            }
            if (this._pendingNavigate != 0)
            {
                if (this._pendingNavigate < 0)
                    NavigateUp();
                else
                    NavigateDown();
                this._pendingNavigate = 0;
            }
            if (this._pendingToggle)
            {
                HandleToggleOrKeyBind();
                this._pendingToggle = false;
            }
            if (this._pendingKeyBindClick >= 0)
            {
                HandleKeyBindClick(this._pendingKeyBindClick);
                this._pendingKeyBindClick = -1;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Handle keyboard input - sets pending state for next frame processing
            if (GameStates.KeyInput.OnPress(Keys.Up))
                this._pendingNavigate = -1;
            if (GameStates.KeyInput.OnPress(Keys.Down))
                this._pendingNavigate = 1;
            if (GameStates.KeyInput.OnPress(Keys.Enter))
                this._pendingToggle = true;
            if (GameStates.KeyInput.OnPress(Keys.Left))
                CycleValueForSelected(-1);
            if (GameStates.KeyInput.OnPress(Keys.Right))
                CycleValueForSelected(1);
            if (GameStates.KeyInput.OnPress(Keys.Escape))
                BackClicked?.Invoke(this, args);
            if (GameStates.KeyInput.OnPress(Keys.Space))
                ApplyClicked?.Invoke(this, args);
            if (GameStates.KeyInput.OnPress(Keys.Delete))
                ResetClicked?.Invoke(this, args);

            // Animate background
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate title
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Update and animate row displays
            UpdateRowDisplays(step);

            // Animate navigation buttons
            this._upButton.Centre = vec2.Lerp(this._upButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.35f), step);
            this._downButton.Centre = vec2.Lerp(this._downButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.63f), step);

            // Animate toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
            this._applyButton.Centre = vec2.Lerp(this._applyButton.Centre, new vec2(APPLY_X, toolbarY), step);
            this._resetButton.Centre = vec2.Lerp(this._resetButton.Centre, new vec2(RESET_X, toolbarY), step);
        }

        private Keys? GetAnyPressedKey()
        {
            // Check for any newly pressed key (excluding modifiers used for navigation)
            Keys[] keysToCheck = (Keys[])Enum.GetValues(typeof(Keys));
            foreach (Keys key in keysToCheck)
            {
                if (key == Keys.None) continue;
                if (GameStates.KeyInput.OnPress(key))
                {
                    return key;
                }
            }
            return null;
        }

        private void HandleToggleOrKeyBind()
        {
            if (this._selectedIndex < 0 || this._selectedIndex >= this._flatItems.Count)
                return;

            SettingsItem selectedItem = this._flatItems[this._selectedIndex];

            if (selectedItem is CategoryItem)
            {
                ToggleCategory();
            }
            else if (selectedItem is KeyBindItem keyBind)
            {
                // Enter listening mode for key binding
                StartKeyBindListening(keyBind);
            }
        }

        private void StartKeyBindListening(KeyBindItem keyBind)
        {
            this._isListeningForKey = true;
            this._listeningKeyBind = keyBind;
        }

        private void HandleKeyBindClick(int itemIndex)
        {
            if (itemIndex < 0 || itemIndex >= this._flatItems.Count)
                return;

            if (this._flatItems[itemIndex] is KeyBindItem keyBind)
            {
                this._selectedIndex = itemIndex;
                StartKeyBindListening(keyBind);
            }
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

        private void UpdateRowDisplays(float step)
        {
            int totalItems = this._flatItems.Count;

            for (int i = 0; i < VISIBLE_ROWS; i++)
            {
                // Cyclic indexing: wrap around (handles negative scroll offset)
                int rawIndex = this._scrollOffset + i;
                // Proper modulo that handles negative numbers
                int itemIndex = totalItems > 0 ? ((rawIndex % totalItems) + totalItems) % totalItems : -1;

                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float y = SCREEN_HEIGHT * yPercent;

                // Staggered animation
                float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);

                if (itemIndex < 0 || totalItems == 0)
                {
                    // Empty row (no items)
                    this._rowLabels[i].Text = string.Empty;
                    this._rowLabels[i].ForceHighlight = false;
                    this._rowLabels[i].MouseOffTextColor = col.White;
                    this._rowLabels[i].InteractEnabled = false;
                    this._rowLabels[i].Scale = 0.65f;
                    this._valueLabels[i].Text = string.Empty;
                    this._leftButtons[i].Text = string.Empty;
                    this._rightButtons[i].Text = string.Empty;
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(CENTER_X, y), step * (0.5f + staggerFactor));
                    continue;
                }

                SettingsItem item = this._flatItems[itemIndex];
                bool isSelected = itemIndex == this._selectedIndex;

                if (item is CategoryItem category)
                {
                    // Category display - left aligned
                    this._rowLabels[i].Text = category.Name;
                    // Use color for selection instead of ForceHighlight (which breaks click detection)
                    this._rowLabels[i].ForceHighlight = false;
                    this._rowLabels[i].MouseOffTextColor = isSelected ? col.Gold : col.White;
                    this._rowLabels[i].InteractEnabled = true;
                    // Expanded category uses larger font
                    float categoryScale = category.IsExpanded ? 0.85f : 0.65f;
                    this._rowLabels[i].Scale = categoryScale;

                    vec2 textSize = this._rowLabels[i].Font.MeasureString(category.Name) * categoryScale;
                    this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);

                    float leftAlignedCenterX = RIGHT_AREA_START + 40f + textSize.X * 0.5f;
                    this._rowLabels[i].Centre = vec2.Lerp(
                        this._rowLabels[i].Centre,
                        new vec2(leftAlignedCenterX, y),
                        step * (0.5f + staggerFactor));
                    this._valueLabels[i].Text = string.Empty;
                    this._leftButtons[i].Text = string.Empty;
                    this._rightButtons[i].Text = string.Empty;
                }
                else if (item is OptionItem option)
                {
                    // Option display: name right-aligned at middle split
                    this._rowLabels[i].Text = option.Name;
                    // Use color for selection instead of ForceHighlight (which breaks click detection)
                    this._rowLabels[i].ForceHighlight = false;
                    this._rowLabels[i].MouseOffTextColor = isSelected ? col.Gold : col.White;
                    this._rowLabels[i].InteractEnabled = true;
                    this._rowLabels[i].Scale = 0.65f;

                    // Right alignment - adjust Centre position so right edge is at OPTION_NAME_X
                    vec2 textSize = this._rowLabels[i].Font.MeasureString(option.Name) * 0.65f;
                    this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                    float rightAlignedCenterX = OPTION_NAME_X - textSize.X * 0.5f;
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(rightAlignedCenterX, y), step * (0.5f + staggerFactor));

                    // Value label at fixed center position (right half)
                    this._valueLabels[i].Text = option.CurrentValue;
                    this._valueLabels[i].Color = isSelected ? col.Gold : col.White;
                    this._valueLabels[i].Scale = 0.65f;
                    vec2 valueSize = this._valueLabels[i].Font.MeasureString(option.CurrentValue) * 0.65f;
                    this._valueLabels[i].Anchor = new vec2(valueSize.X * 0.5f, valueSize.Y * 0.5f);
                    this._valueLabels[i].Centre = vec2.Lerp(this._valueLabels[i].Centre, new vec2(VALUE_CENTER_X, y), step * (0.5f + staggerFactor));

                    // Left button (<) at fixed position - show text to enable button
                    this._leftButtons[i].Text = MenuLocalization.UISettingsValueLeft ?? "<";
                    this._leftButtons[i].Scale = 0.65f;
                    this._leftButtons[i].Centre = vec2.Lerp(this._leftButtons[i].Centre, new vec2(VALUE_LEFT_X, y), step * (0.5f + staggerFactor));

                    // Right button (>) at fixed position - show text to enable button
                    this._rightButtons[i].Text = MenuLocalization.UISettingsValueRight ?? ">";
                    this._rightButtons[i].Scale = 0.65f;
                    this._rightButtons[i].Centre = vec2.Lerp(this._rightButtons[i].Centre, new vec2(VALUE_RIGHT_X, y), step * (0.5f + staggerFactor));
                }
                else if (item is KeyBindItem keyBind)
                {
                    // Key bind display: name right-aligned at middle split
                    this._rowLabels[i].Text = keyBind.Name;
                    this._rowLabels[i].ForceHighlight = false;
                    bool isListening = this._isListeningForKey && this._listeningKeyBind == keyBind;
                    this._rowLabels[i].MouseOffTextColor = isListening ? col.Gold : (isSelected ? col.Gold : col.White);
                    this._rowLabels[i].InteractEnabled = true;
                    this._rowLabels[i].Scale = 0.65f;

                    // Right alignment - adjust Centre position so right edge is at OPTION_NAME_X
                    vec2 textSize = this._rowLabels[i].Font.MeasureString(keyBind.Name) * 0.65f;
                    this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                    float rightAlignedCenterX = OPTION_NAME_X - textSize.X * 0.5f;
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(rightAlignedCenterX, y), step * (0.5f + staggerFactor));

                    // Value label - show "Press any key..." when listening, otherwise show bound key
                    string displayValue = isListening
                        ? (MenuLocalization.UISettingsPressAnyKey ?? "Press any key...")
                        : keyBind.CurrentValue;
                    this._valueLabels[i].Text = displayValue;
                    this._valueLabels[i].Color = isListening ? col.Gold : (isSelected ? col.Gold : col.White);
                    this._valueLabels[i].Scale = 0.65f;
                    vec2 valueSize = this._valueLabels[i].Font.MeasureString(displayValue) * 0.65f;
                    this._valueLabels[i].Anchor = new vec2(valueSize.X * 0.5f, valueSize.Y * 0.5f);
                    this._valueLabels[i].Centre = vec2.Lerp(this._valueLabels[i].Centre, new vec2(VALUE_CENTER_X, y), step * (0.5f + staggerFactor));

                    // No < > buttons for key bindings (press Enter to rebind)
                    this._leftButtons[i].Text = string.Empty;
                    this._rightButtons[i].Text = string.Empty;

                    if (!this._isListeningForKey && MouseSystem.IsLeftClick())
                    {
                        rect valueArea = new rect(this._valueLabels[i].Centre - valueSize / 2f, valueSize);
                        if (valueArea.Contains(this.SceneData.SurfaceManager.Default.GetMouseXY()))
                        {
                            this._pendingKeyBindClick = itemIndex;
                        }
                    }
                }
                else if (item is SeparatorItem separator)
                {
                    // Separator display (left aligned, under category name) - not interactive
                    this._rowLabels[i].Text = separator.Name;
                    this._rowLabels[i].ForceHighlight = false;
                    this._rowLabels[i].MouseOffTextColor = col.White;
                    this._rowLabels[i].InteractEnabled = false;
                    this._rowLabels[i].Scale = 0.65f;

                    vec2 textSize = this._rowLabels[i].Font.MeasureString(separator.Name) * 0.65f;
                    this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);

                    float leftAlignedCenterX = RIGHT_AREA_START + 40f + textSize.X * 0.5f;
                    this._rowLabels[i].Centre = vec2.Lerp(
                        this._rowLabels[i].Centre,
                        new vec2(leftAlignedCenterX, y),
                        step * (0.5f + staggerFactor));
                    this._valueLabels[i].Text = string.Empty;
                    this._leftButtons[i].Text = string.Empty;
                    this._rightButtons[i].Text = string.Empty;
                }
                else // EmptyItem
                {
                    this._rowLabels[i].Text = string.Empty;
                    this._rowLabels[i].ForceHighlight = false;
                    this._rowLabels[i].MouseOffTextColor = col.White;
                    this._rowLabels[i].InteractEnabled = false;
                    this._rowLabels[i].Scale = 0.65f;
                    this._valueLabels[i].Text = string.Empty;
                    this._leftButtons[i].Text = string.Empty;
                    this._rightButtons[i].Text = string.Empty;
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(CENTER_X, y), step * (0.5f + staggerFactor));
                }
                // Row label clicks are handled centrally in Update; InteractEnabled enables hover effect
            }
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

        public void SlideOut(IFrameEventArgs args)
        {
            this.InstanceDestroy(args);
        }

        /// <summary>
        /// Background overlay that draws a gradient semi-transparent black tint on the right 75% of the screen.
        /// </summary>
        private class BackgroundOverlay : GameEntity<UISceneData>
        {
            public float OverlayAlpha { get; set; } = 0f;

            public override void Update(IFrameEventArgs args)
            {
            }

            public override void Draw(IFrameEventArgs args)
            {
                AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                int startX = (int)RIGHT_AREA_START;
                int totalWidth = (int)RIGHT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    int localX = totalWidth * i / gradientSteps;
                    int nextLocalX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextLocalX - localX;
                    int x = startX + localX;

                    float t = (float)(gradientSteps - 1 - i) / gradientSteps;
                    float alpha = this.OverlayAlpha * (1f - t * 0.7f);
                    col color = new col(0f, 0f, 0f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
