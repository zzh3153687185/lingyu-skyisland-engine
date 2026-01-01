using System;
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
    /// Takes up right 75% of the screen width with mirror on the left 25%.
    /// Shows developer credits and a link to the GitHub page.
    /// </summary>
    private class DeveloperPanel : GameObject<UISceneData>
    {
        private const float SCREEN_WIDTH = 800f;
        private const float SCREEN_HEIGHT = 480f;
        private const float RIGHT_AREA_START = 200f; // 25% of 800 - where right panel starts
        private const float RIGHT_AREA_WIDTH = 600f; // 75% of 800

        private BackgroundOverlay _backgroundOverlay = null!;

        private TextEntity<UISceneData> _title = null!;
        private TextEntity<UISceneData>[] _creditLabels = null!;
        private LightTextButton<UISceneData> _githubButton = null!;
        private LightTextButton<UISceneData> _backButton = null!;

        // Navigation elements (left 5% column)
        private LightTextButton<UISceneData> _firstButton = null!;
        private LightTextButton<UISceneData> _prevButton = null!;
        private TextEntity<UISceneData> _currentPageLabel = null!;
        private TextEntity<UISceneData> _pageSeparator = null!;
        private TextEntity<UISceneData> _totalPageLabel = null!;
        private LightTextButton<UISceneData> _nextButton = null!;
        private LightTextButton<UISceneData> _lastButton = null!;

        private int _pageIndex = 0;
        private int _totalPages = 1;

        /// <summary>
        /// Set to true to mark this panel for destruction on next update.
        /// </summary>
        public bool MarkedForDestruction { get; set; } = false;

        /// <summary>
        /// Fired when the GitHub Page button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? GithubClicked;

        /// <summary>
        /// Fired when the Back button is clicked.
        /// </summary>
        public event GameEventHandler<IGameEventArgs>? BackClicked;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);

            ISurface surface = this.SceneData.SurfaceManager.Default;

            // Create background overlay that draws the gradient
            this._backgroundOverlay = new BackgroundOverlay
            {
                Surface = surface
            };
            this.AddInstance(this._backgroundOverlay);

            // Use fallback strings in case localization isn't loaded
            string titleText = MenuLocalization.UIDeveloperTitle ?? "Developer";

            // Title at 10.5% height (center of 21% area), right aligned
            // Start off-screen to the right
            this._title = new TextEntity<UISceneData>(titleText)
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.105f), // Start off-screen right
                Scale = 1f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f,
                Depth = 0.1f
            };
            // Right align the title by setting anchor to right edge
            vec2 titleSize = this._title.Font.MeasureString(titleText);
            this._title.Anchor = new vec2(titleSize.X, titleSize.Y * 0.5f);
            this.AddInstance(this._title);

            // Create 8 credit labels with specific content:
            // Line 1: Programming (category)
            // Line 2: T-mas (name)
            // Line 3: Game Design (category)
            // Line 4: empty
            // Line 5: Art & Audio (category)
            // Line 6: empty
            // Line 7: Quality Assurance (category)
            // Line 8: SpadeZ (name)
            string[] creditTexts =
            [
                MenuLocalization.UIDeveloperProgramming ?? "Programming",
                MenuLocalization.UIDeveloperProgrammer1 ?? "T-mas",
                MenuLocalization.UIDeveloperGameDesign ?? "Game Design",
                "", // empty
                MenuLocalization.UIDeveloperArtAudio ?? "Art & Audio",
                "", // empty
                MenuLocalization.UIDeveloperQA ?? "Quality Assurance",
                MenuLocalization.UIDeveloperQA1 ?? "SpadeZ"
            ];

            this._creditLabels = new TextEntity<UISceneData>[8];
            for (int i = 0; i < 8; i++)
            {
                // Layout: 21% title, 8 rows of 7% each (56%), 8% empty, 7% toolbar, 8% empty
                // Options start at 21%, center of each 7% row is at +3.5%
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;

                this._creditLabels[i] = new TextEntity<UISceneData>(creditTexts[i])
                {
                    Surface = surface,
                    Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * yPercent), // Start off-screen right
                    Scale = 0.85f,
                    Color = col.White,
                    ShadowColor = new col(0.1f, 0.1f, 0.1f, 0.8f),
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f
                };
                // Right align
                if (!string.IsNullOrEmpty(creditTexts[i]))
                {
                    vec2 creditSize = this._creditLabels[i].Font.MeasureString(creditTexts[i]);
                    this._creditLabels[i].Anchor = new vec2(creditSize.X, creditSize.Y * 0.5f);
                }
                this.AddInstance(this._creditLabels[i]);
            }

            // Create navigation buttons in the left 5% column (200-240px, center at 220)
            // Row 1 (at 21%): first button
            this._firstButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsFirstPage ?? "^^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.245f),
                Scale = 0.65f
            };
            this._firstButton.LeftClick += (_, _) => SetPage(0);
            this.AddInstance(this._firstButton);

            // Row 2 (at 28%): prev button
            this._prevButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsPrevPage ?? "^")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.315f),
                Scale = 0.65f
            };
            this._prevButton.LeftClick += (_, _) => ChangePage(-1);
            this.AddInstance(this._prevButton);

            // Row 4 (at 42%): current page index
            this._currentPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.42f),
                Scale = 0.65f,
                Color = col.White,
                Depth = 0.1f
            };
            this.AddInstance(this._currentPageLabel);

            // Separator between current and total page (at 49%)
            this._pageSeparator = new TextEntity<UISceneData>(MenuLocalization.UIWorldsPageSeparator ?? "-")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.49f),
                Scale = 0.65f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._pageSeparator);

            // Row 5 (at 56%): total page index
            this._totalPageLabel = new TextEntity<UISceneData>("1")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.56f),
                Scale = 0.65f,
                Color = col.Silver,
                Depth = 0.1f
            };
            this.AddInstance(this._totalPageLabel);

            // Row 7 (at 63%): next button
            this._nextButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsNextPage ?? "v")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.665f),
                Scale = 0.65f
            };
            this._nextButton.LeftClick += (_, _) => ChangePage(1);
            this.AddInstance(this._nextButton);

            // Row 8 (at 70%): last button
            this._lastButton = new LightTextButton<UISceneData>(MenuLocalization.UIWorldsLastPage ?? "vv")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, SCREEN_HEIGHT * 0.735f),
                Scale = 0.65f
            };
            this._lastButton.LeftClick += (_, _) => SetPage(this._totalPages - 1);
            this.AddInstance(this._lastButton);

            // Toolbar buttons at 88.5% height (85% + 7%/2) - after 8% empty space
            float toolbarY = SCREEN_HEIGHT * 0.885f;

            // GitHub Page button (spans left 2/3 of right 75% area - wider button)
            // Center at 200 + 200 = 400 (center of first 2/3)
            this._githubButton = new LightTextButton<UISceneData>(MenuLocalization.UIDeveloperGithub ?? "Github Page")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._githubButton.LeftClick += (sender, args) => GithubClicked?.Invoke(this, args);
            this.AddInstance(this._githubButton);

            // Back button (right third of right 75% area)
            this._backButton = new LightTextButton<UISceneData>(MenuLocalization.UIBack ?? "Back")
            {
                Surface = surface,
                Centre = new vec2(SCREEN_WIDTH + 300, toolbarY),
                Scale = 0.85f
            };
            this._backButton.LeftClick += (sender, args) => BackClicked?.Invoke(this, args);
            this.AddInstance(this._backButton);
        }

        // Target positions for slide-in animation (from right side)
        // Right 75% area is from x=200 to x=800
        // Layout: left 5% (200-240) for navigation, right 70% (240-800) for content
        // Navigation center at 220
        private const float NAV_BUTTON_X = 220f;
        private const float PAGE_LABEL_X = 220f;
        // Title at 5% margin from right edge = 800 - 40 = 760
        private const float TITLE_X = 760f;
        // Credits at same position as title
        private const float CREDIT_X = 760f;
        // Toolbar buttons:
        // GitHub button spans left 2/3: center at 200 + (400/2) = 400
        // Back button at right 1/3: center at 200 + 400 + (200/2) = 700
        private const float GITHUB_X = 400f;
        private const float BACK_X = 700f;

        private float _slideProgress = 0f;

        public override void Update(IFrameEventArgs args)
        {
            // Check if marked for destruction
            if (this.MarkedForDestruction)
            {
                this.InstanceDestroy(args);
                return;
            }

            float step = args.TimeElapsed * 0.15f;
            this._slideProgress = Lerp(this._slideProgress, 1f, step);

            // Animate background alpha
            this._backgroundOverlay.OverlayAlpha = Lerp(this._backgroundOverlay.OverlayAlpha, 0.85f, step);

            // Animate title sliding in from right
            this._title.Centre = vec2.Lerp(
                this._title.Centre,
                new vec2(TITLE_X, SCREEN_HEIGHT * 0.105f),
                step
            );

            // Animate credit labels sliding in with staggered effect
            for (int i = 0; i < 8; i++)
            {
                // Same layout as Initialize: 21% + row * 7% + 3.5% center offset
                float yPercent = 0.21f + (i * 0.07f) + 0.035f;
                float staggerFactor = MathF.Max(0, this._slideProgress - i * 0.05f);
                this._creditLabels[i].Centre = vec2.Lerp(
                    this._creditLabels[i].Centre,
                    new vec2(CREDIT_X, SCREEN_HEIGHT * yPercent),
                    step * (0.5f + staggerFactor)
                );
            }

            // Animate navigation buttons sliding in (from right, staggered)
            float stagger1 = MathF.Max(0, this._slideProgress - 0.05f);
            this._firstButton.Centre = vec2.Lerp(this._firstButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.245f), step * (0.5f + stagger1));

            float stagger2 = MathF.Max(0, this._slideProgress - 0.10f);
            this._prevButton.Centre = vec2.Lerp(this._prevButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.315f), step * (0.5f + stagger2));

            float stagger3 = MathF.Max(0, this._slideProgress - 0.15f);
            this._currentPageLabel.Centre = vec2.Lerp(this._currentPageLabel.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.42f), step * (0.5f + stagger3));

            float stagger3b = MathF.Max(0, this._slideProgress - 0.175f);
            this._pageSeparator.Centre = vec2.Lerp(this._pageSeparator.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.49f), step * (0.5f + stagger3b));

            float stagger4 = MathF.Max(0, this._slideProgress - 0.20f);
            this._totalPageLabel.Centre = vec2.Lerp(this._totalPageLabel.Centre, new vec2(PAGE_LABEL_X, SCREEN_HEIGHT * 0.56f), step * (0.5f + stagger4));

            float stagger5 = MathF.Max(0, this._slideProgress - 0.25f);
            this._nextButton.Centre = vec2.Lerp(this._nextButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.665f), step * (0.5f + stagger5));

            float stagger6 = MathF.Max(0, this._slideProgress - 0.30f);
            this._lastButton.Centre = vec2.Lerp(this._lastButton.Centre, new vec2(NAV_BUTTON_X, SCREEN_HEIGHT * 0.735f), step * (0.5f + stagger6));

            // Update page indicators
            this._currentPageLabel.Text = (this._pageIndex + 1).ToString();
            this._totalPageLabel.Text = this._totalPages.ToString();

            // Animate toolbar buttons sliding in
            float toolbarY = SCREEN_HEIGHT * 0.885f;
            this._githubButton.Centre = vec2.Lerp(this._githubButton.Centre, new vec2(GITHUB_X, toolbarY), step);
            this._backButton.Centre = vec2.Lerp(this._backButton.Centre, new vec2(BACK_X, toolbarY), step);

            // Escape: back to UIScene
            if (GameStates.KeyInput.OnPress(Keys.Escape))
            {
                BackClicked?.Invoke(this, args);
            }
        }

        private void ChangePage(int delta)
        {
            this._pageIndex += delta;
            if (this._pageIndex < 0) this._pageIndex = this._totalPages - 1;
            if (this._pageIndex >= this._totalPages) this._pageIndex = 0;
        }

        private void SetPage(int index)
        {
            if (index < 0 || index >= this._totalPages) return;
            this._pageIndex = index;
        }

        /// <summary>
        /// Background overlay that draws a gradient semi-transparent black tint on the right 75% of the screen.
        /// This is symmetrical to SelectWorldPanel's overlay on the left.
        /// </summary>
        private class BackgroundOverlay : GameEntity<UISceneData>
        {
            /// <summary>
            /// Alpha value for the overlay animation. 0 = invisible, 1 = fully visible.
            /// </summary>
            public float OverlayAlpha { get; set; } = 0f;

            public override void Update(IFrameEventArgs args)
            {
                // No update logic needed, alpha is set from parent
            }

            public override void Draw(IFrameEventArgs args)
            {
                AuraSpriteBatch spb = GameStates.Global.SpriteBatch;

                // Draw gradient semi-transparent black overlay on right 75% of screen
                // This is symmetrical to SelectWorldPanel - gradient fades from right to left
                // Use integer pixel positions to avoid gaps/overlaps from floating point errors
                int startX = (int)RIGHT_AREA_START;
                int totalWidth = (int)RIGHT_AREA_WIDTH;
                int gradientSteps = 120;

                for (int i = 0; i < gradientSteps; i++)
                {
                    // Calculate exact integer pixel boundaries to avoid gaps/overlaps
                    int localX = totalWidth * i / gradientSteps;
                    int nextLocalX = totalWidth * (i + 1) / gradientSteps;
                    int width = nextLocalX - localX;
                    int x = startX + localX;

                    // t goes from 0 (at right edge) to 1 (at left edge of right area)
                    float t = (float)(gradientSteps - 1 - i) / gradientSteps;
                    // Fade alpha from full on right to less on left
                    float alpha = this.OverlayAlpha * (1f - t * 0.7f);
                    // Semi-transparent black color
                    col color = new col(0f, 0f, 0f, alpha);

                    rect area = new rect(x, 0, width, SCREEN_HEIGHT);
                    // Draw at depth 0.02 to be on top of background (0.01) but behind text (0.1)
                    spb.Draw(Textures.PixUnit, area, null, color, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, 0.02f);
                }
            }
        }
    }
}
