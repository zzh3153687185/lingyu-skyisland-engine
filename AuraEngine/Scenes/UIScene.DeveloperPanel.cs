using System;
using System.Collections.Generic;
using AuraEngine.AssetLoading;
using AuraEngine.Framework;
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
    /// Developer panel that slides in from the right of the UIScene.
    /// Similar layout to SettingsPanel but with non-interactive expanded categories.
    /// </summary>
    private class DeveloperPanel : GameObject<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;
        private const float RIGHT_AREA_START = 200f;
        private const float RIGHT_AREA_WIDTH = 600f;
        private const int VISIBLE_ROWS = 8;

        #region Data Structures

        private class DisplayItem
        {
            public string Text { get; set; } = string.Empty;
            public bool IsCategory { get; set; } = false;
            public bool IsSelectable => IsCategory;
        }

        #endregion

        #region Fields

        private BackgroundRightOverlay _backgroundOverlay = null!;
        private TextEntity<UISceneData> _title = null!;

        // Display items (categories and names)
        private List<DisplayItem> _items = null!;

        // Row display elements
        private TextEntity<UISceneData>[] _rowLabels = null!;

        // Navigation buttons
        private LightTextButton<UISceneData> _upButton = null!;
        private LightTextButton<UISceneData> _downButton = null!;

        // Toolbar buttons
        private LightTextButton<UISceneData> _backButton = null!;
        private LightTextButton<UISceneData> _githubButton = null!;

        // Navigation state
        private int _selectedIndex = 0;
        private int _scrollOffset = 0;

        private float _slideProgress = 0f;

        #endregion

        #region Properties and Events

        public bool MarkedForDestruction { get; set; } = false;

        public event GameEventHandler<IGameEventArgs>? BackClicked;
        public event GameEventHandler<IGameEventArgs>? GithubClicked;

        #endregion

        #region Layout Constants

        private const float NAV_BUTTON_X = 220f;
        private const float TITLE_X = 760f;
        private const float GITHUB_X = 400f;
        private const float BACK_X = 700f;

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
            string titleText = MenuLocalization.UIDeveloperTitle ?? "Contributors";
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

            // Initialize display items
            InitializeItems();

            // Create row display elements
            this._rowLabels = new TextEntity<UISceneData>[VISIBLE_ROWS];

            for (int i = 0; i < VISIBLE_ROWS; i++)
            {
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float y = SCREEN_HEIGHT * yPercent;

                this._rowLabels[i] = new TextEntity<UISceneData>(string.Empty)
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, y),
                    Scale = 0.65f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                this.AddInstance(this._rowLabels[i]);
            }

            // Navigation buttons
            this._upButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsNavUp ?? "^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.35f),
                Scale = 0.65f
            };
            this._upButton.LeftClick += (_, _) => NavigateUp();
            this.AddInstance(this._upButton);

            this._downButton = new LightTextButton<UISceneData>(MenuLocalization.UISettingsNavDown ?? "v")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.63f),
                Scale = 0.65f
            };
            this._downButton.LeftClick += (_, _) => NavigateDown();
            this.AddInstance(this._downButton);

            // Toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            this._githubButton = new LightTextButton<UISceneData>(MenuLocalization.UIDeveloperGithub ?? "Github Page")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._githubButton.LeftClick += (sender, args) => GithubClicked?.Invoke(this, args);
            this.AddInstance(this._githubButton);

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

        private void InitializeItems()
        {
            this._items = new List<DisplayItem>
            {
                // Programming category
                new DisplayItem
                {
                    Text = MenuLocalization.UIDeveloperProgramming ?? "Programming",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = MenuLocalization.UIDeveloperProgrammer1 ?? "T-mas"
                },
                new DisplayItem
                {
                    Text = "Placeholder Programmer"
                },

                // Game Design category
                new DisplayItem
                {
                    Text = MenuLocalization.UIDeveloperGameDesign ?? "Game Design",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = "Placeholder Designer"
                },

                // Art category
                new DisplayItem
                {
                    Text = "Art",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = "Placeholder Artist"
                },

                // Audio category
                new DisplayItem
                {
                    Text = "Audio",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = "Placeholder Musician"
                },

                // Quality Assurance category
                new DisplayItem
                {
                    Text = MenuLocalization.UIDeveloperQA ?? "Quality Assurance",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = MenuLocalization.UIDeveloperQA1 ?? "SpadeZ"
                },
                new DisplayItem
                {
                    Text = "Placeholder Tester"
                },

                // Special Thanks category
                new DisplayItem
                {
                    Text = "Special Thanks",
                    IsCategory = true
                },
                new DisplayItem
                {
                    Text = "Community Members"
                }
            };
        }

        private int FindNextSelectableIndex(int fromIndex, int direction)
        {
            int index = fromIndex + direction;
            int iterations = 0;
            int maxIterations = this._items.Count;

            while (iterations < maxIterations)
            {
                if (index < 0)
                    index = this._items.Count - 1;
                else if (index >= this._items.Count)
                    index = 0;

                if (this._items[index].IsSelectable)
                    return index;

                index += direction;
                iterations++;
            }

            return fromIndex;
        }

        private void NavigateUp()
        {
            int totalItems = this._items.Count;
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
                    this._scrollOffset = newIndex;
                }
                else
                {
                    // Normal up navigation
                    if (this._selectedIndex < this._scrollOffset)
                    {
                        this._scrollOffset = this._selectedIndex;
                    }
                }
            }
        }

        private void NavigateDown()
        {
            int totalItems = this._items.Count;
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
                    this._scrollOffset = newIndex - VISIBLE_ROWS + 1;
                }
                else
                {
                    // Normal down navigation
                    if (this._selectedIndex >= this._scrollOffset + VISIBLE_ROWS)
                    {
                        this._scrollOffset = this._selectedIndex - VISIBLE_ROWS + 1;
                    }
                }
            }
        }

        public override void Update(IFrameEventArgs args)
        {
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Handle keyboard input
            if (GameStates.KeyInput.OnPress(Keys.Up))
                NavigateUp();
            if (GameStates.KeyInput.OnPress(Keys.Down))
                NavigateDown();
            if (GameStates.KeyInput.OnPress(Keys.Escape))
                BackClicked?.Invoke(this, args);
            if (GameStates.KeyInput.OnPress(Keys.Space) || GameStates.KeyInput.OnPress(Keys.Enter))
                GithubClicked?.Invoke(this, args);

            // Animate background
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate title
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Update row displays
            UpdateRowDisplays(step);

            // Animate navigation buttons
            this._upButton.Centre = vec2.Lerp(this._upButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.35f), step);
            this._downButton.Centre = vec2.Lerp(this._downButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.63f), step);

            // Animate toolbar buttons
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._githubButton.Centre = vec2.Lerp(this._githubButton.Centre, new vec2(GITHUB_X, toolbarY), step);
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);
        }

        private void UpdateRowDisplays(float step)
        {
            int totalItems = this._items.Count;

            for (int i = 0; i < VISIBLE_ROWS; i++)
            {
                // Handle negative scroll offset with modulo for cyclic display
                int itemIndex = this._scrollOffset + i;
                if (totalItems > 0)
                {
                    itemIndex = ((itemIndex % totalItems) + totalItems) % totalItems;
                }

                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float y = SCREEN_HEIGHT * yPercent;

                // Staggered animation
                float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);

                if (totalItems == 0 || itemIndex < 0 || itemIndex >= totalItems)
                {
                    // Empty row
                    this._rowLabels[i].Text = string.Empty;
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(500f, y), step * (0.5f + staggerFactor));
                    continue;
                }

                DisplayItem item = this._items[itemIndex];
                bool isSelected = itemIndex == this._selectedIndex;

                this._rowLabels[i].Text = item.Text;

                if (item.IsCategory)
                {
                    // Category display - left aligned, larger font
                    this._rowLabels[i].Scale = 0.85f;
                    this._rowLabels[i].Color = isSelected ? col.Gold : col.White;

                    // Left alignment
                    if (!string.IsNullOrEmpty(item.Text))
                    {
                        vec2 textSize = this._rowLabels[i].Font.MeasureString(item.Text) * 0.85f;
                        this._rowLabels[i].Anchor = new vec2(0f, textSize.Y * 0.5f);
                    }
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(RIGHT_AREA_START + 40f, y), step * (0.5f + staggerFactor));
                }
                else if (!string.IsNullOrEmpty(item.Text))
                {
                    // Name display - center aligned
                    this._rowLabels[i].Scale = 0.65f;
                    this._rowLabels[i].Color = col.White;

                    vec2 textSize = this._rowLabels[i].Font.MeasureString(item.Text) * 0.65f;
                    this._rowLabels[i].Anchor = new vec2(textSize.X * 0.5f, textSize.Y * 0.5f);
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(500f, y), step * (0.5f + staggerFactor));
                }
                else
                {
                    // Empty item
                    this._rowLabels[i].Centre = vec2.Lerp(this._rowLabels[i].Centre, new vec2(500f, y), step * (0.5f + staggerFactor));
                }
            }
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
