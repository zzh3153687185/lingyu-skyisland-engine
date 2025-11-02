using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace AuraEngine.Framework.Scenes
{
    public sealed partial class UIScene
    {
        private class Controls : GameObject<UISceneData>
        {
#if FALSE
            private bool _buttonInitialized = false;

            private Button? _playButton, _wikiButton, _settingsButton, _creditsButton;
            private Button[] _buttons = [];

            private bool _down = false;
#endif

#if FALSE
            private void InitializeButton()
            {
                var surfDefault = this.SceneData.SurfaceManager.Default;
                this._playButton = new Button(new vec2(210, 170), new rect(14, 46, 62, 62))
                {
                    Surface = surfDefault
                };
                this._wikiButton = new Button(new vec2(320, 312), new rect(92, 46, 62, 62))
                {
                    Surface = surfDefault
                };
                this._settingsButton = new Button(new vec2(480, 312), new rect(92, 120, 62, 62))
                {
                    Surface = surfDefault
                };
                this._creditsButton = new Button(new vec2(590, 170), new rect(92, 194, 62, 62))
                {
                    Surface = surfDefault
                };
                this._buttons = [this._playButton, this._wikiButton, this._settingsButton, this._creditsButton];
                for (int i = 0; i < 4; i++)
                {
                    Button cur = this._buttons[i];
                    this.RunAfter(i * 8f + 30f, () => this.AddInstance(cur));
                    cur.LeftClick += this.MoveDown;
                }
            }

            private void MoveDown(object? sender, IGameEventArgs e)
            {
                this._down = true;
                GameStates.Global.GameSettings.EscQuit = false;
            }
            private void MoveUp(object? _, IGameEventArgs __)
            {
                this._down = false;
                this.RunWhen(_ => !GameStates.KeyInput.Hold(Keys.Escape), () =>
                {
                    GameStates.Global.GameSettings.EscQuit = true;
                });
            }

            private float yRoll = 0.0f;

            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                alp = MathF.Min(1.0f, alp + args.TimeElapsed / 20f);
                GameStates.Global.GameSettings.MasterAlpha = alp;

                if (this._down && GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    this.MoveUp(this, args);
                }

#if DEBUG
                // debug reset
                if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.R))
                {
                    List<IGameObject> children = [];
                    this.Extract(children);
                    this._down = false;
                    foreach (var child in children)
                    {
                        if (child == this) continue;
                        child.InstanceDestroy(args);
                    }
                    this._buttonInitialized = false;
                }
#endif
                if (alp >= 0.99f && !this._buttonInitialized)
                {
                    this._buttonInitialized = true;
                    this.InitializeButton();
                }

                this.yRoll = Lerp(this.yRoll, this._down ? -320f : 0f, args.TimeElapsed * 0.19f);
                this.SceneData.SurfaceManager.Default.Transform = Matrix.CreateTranslation(0f, this.yRoll, 0f);
            }
#endif
            private class TextButton(string text) : TextEntity(text)
            {
                private PointLightShader _shd = null!;
                public override void Initialize(ISceneData data)
                {
                    base.Initialize(data);
                    base.Shader = null;
                    this._shd = this.SceneData.ShaderManager.Create<PointLightShader>();
                    this.Depth = 0.1f;
                }
                float _mouseOn = 0.0f;
                public override void Update(IFrameEventArgs args)
                {
                    base.Update(args);

                    vec2 textSize = this.MeasureString();
                    var area = new rect(this.Centre - textSize / 2f, textSize);
                    if(area.Contains(this.Surface.GetMouseUV()))
                    {
                        this._mouseOn = Lerp(this._mouseOn, 1.0f, args.TimeElapsed * 0.2f);
                        if (MouseSystem.IsLeftClick())
                        {
                            this.OnLeftClick();
                        }
                    }
                    else
                    {
                        this._mouseOn = Lerp(this._mouseOn, 0.0f, args.TimeElapsed * 0.2f);
                    }
                    this.ShadowOffset = vec2.One * 1.5f;
                    this.ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f);
                }
                public event GameEventHandler<IGameEventArgs>? LeftClick;
                protected void OnLeftClick()
                {
                    LeftClick?.Invoke(this, IGameEventArgs.Empty);
                }
                public override void Draw(IFrameEventArgs args)
                {
                    vec2 textSize = this.MeasureString();
                    // draw a light as background for text
                    var spb = GameStates.Global.SpriteBatch;
                    spb.Draw(
                        Textures.PixUnit,
                        new rect(this.Centre - textSize / 2f, textSize),
                        null, col.Lerp(col.White, col.Gold, _mouseOn), 0.0f, 
                        textSize / 2f, vec2.One * Lerp(1.65f, 1.8f, _mouseOn), SpriteEffects.None,
                        0.9f, this._shd
                    );
                    this._shd.Intensity = Lerp(0.3f, 0.4f, _mouseOn);
                    this._shd.Radius = new vec2(0.45f, 0.5f);
                    this._shd.OutIntensity = 0.0f;
                    this._shd.Gamma = 0.5f;
                    base.Color = col.Lerp(col.White, new col(1.0f, 0.9f, 0.7f, 1.0f), _mouseOn);

                    base.Draw(args);
                }
            }
            private ImageEntity _title = null!;
            private TextButton
                _start = null!,
                _continue = null!,
                _selectWorld = null!,
                _settings = null!,
                _mods = null!,
                _contributors = null!;
            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.AddInstance(this._title = new ImageEntity(Textures.TitleUI)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(400, -100)
                });
                this.AddInstance(this._start = new TextButton(Localization.UINewWorld)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 240),
                });
                this.AddInstance(this._continue = new TextButton(Localization.UIContinue)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 300),
                });
                this.AddInstance(this._selectWorld = new TextButton(Localization.UIWorldsList)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 360),
                });
                this.AddInstance(this._settings = new TextButton(Localization.UISettings)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 240),
                });
                this.AddInstance(this._mods = new TextButton(Localization.UIMods)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 300),
                });
                this.AddInstance(this._contributors = new TextButton(Localization.UIContributors)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 360),
                });
                this.Extract().Foreach(s =>
                {
                    if (s is TextButton bt) bt.Scale = 1f;
                });
            }
            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                alp = MathF.Min(1.0f, alp + args.TimeElapsed / 20f);
                GameStates.Global.GameSettings.MasterAlpha = alp;
                this._title.Depth = 0.1f;
                if (args.SceneTime >= 50f)
                {
                    float step = args.TimeElapsed * 0.1f;
                    this._title.Centre = vec2.Lerp(this._title.Centre, new vec2(400, 97), step);
                    this._start.Centre = vec2.Lerp(this._start.Centre, new vec2(156, 240), step);
                    this._continue.Centre = vec2.Lerp(this._continue.Centre, new vec2(156, 300), step);
                    this._selectWorld.Centre = vec2.Lerp(this._selectWorld.Centre, new vec2(156, 360), step);
                    this._settings.Centre = vec2.Lerp(this._settings.Centre, new vec2(800 - 156, 240), step);
                    this._mods.Centre = vec2.Lerp(this._mods.Centre, new vec2(800 - 156, 300), step);
                    this._contributors.Centre = vec2.Lerp(this._contributors.Centre, new vec2(800 - 156, 360), step);
                }
            }
        }
    }
}