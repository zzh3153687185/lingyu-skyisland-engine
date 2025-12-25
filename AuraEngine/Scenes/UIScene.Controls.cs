using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using AuraEngine.Framework;
using AuraEngine.Sandbox;
using AuraEngine.Profile;

namespace AuraEngine.Scenes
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
            private ImageEntity _title = null!;
            private LightTextButton
                _continue = null!,
                _createWorld = null!,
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
                this.AddInstance(this._continue = new LightTextButton(MenuLocalization.UIContinue)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 240),
                });
                if (GlobalProfile.Instance.LastPlayedWorld.IsNullOrEmpty())
                {
                    _continue.InteractEnabled = false;
                    this._continue.MouseOffTextColor = col.Silver;
                    this._continue.MouseOnTextColor = col.Silver;
                }
                _continue.LeftClick += (obj, args) =>
                {
                    InteractHelper.Continue(SceneData);
                };
                this.AddInstance(this._createWorld = new LightTextButton(MenuLocalization.UINewWorld)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 300),
                });
                _createWorld.LeftClick += (obj, args) =>
                {
                    _createWorld.InteractEnabled = false;
                    InteractHelper.NewWorld(SceneData);
                };
                this.AddInstance(this._selectWorld = new LightTextButton(MenuLocalization.UIWorldsList)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(-300, 360),
                });
                // After left click select world, 
                _selectWorld.LeftClick += (obj, args) =>
                {
                    InteractHelper.SelectWorld(SceneData);
                };
                this.AddInstance(this._settings = new LightTextButton(MenuLocalization.UISettings)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 240),
                });
                this.AddInstance(this._mods = new LightTextButton(MenuLocalization.UIMods)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 300),
                });
                this.AddInstance(this._contributors = new LightTextButton(MenuLocalization.UIContributors)
                {
                    Surface = this.SceneData.SurfaceManager.Default,
                    Centre = new vec2(800 + 300, 360),
                });
                this._contributors.LeftClick += (objs, args) =>
                {
                    InteractHelper.ShowContributors();
                };
                this.Extract().Foreach(s =>
                {
                    if (s is LightTextButton bt) bt.Scale = 1f;
                });
            }
            public override void Update(IFrameEventArgs args)
            { 
                this._title.Depth = 0.1f;
                if (args.SceneTime >= 50f)
                {
                    float step = args.TimeElapsed * 0.1f;
                    this._title.Centre = vec2.Lerp(this._title.Centre, new vec2(400, 97), step);
                    this._continue.Centre = vec2.Lerp(this._continue.Centre, new vec2(156, 240), step);
                    this._createWorld.Centre = vec2.Lerp(this._createWorld.Centre, new vec2(156, 300), step);
                    this._selectWorld.Centre = vec2.Lerp(this._selectWorld.Centre, new vec2(156, 360), step);
                    this._settings.Centre = vec2.Lerp(this._settings.Centre, new vec2(800 - 156, 240), step);
                    this._mods.Centre = vec2.Lerp(this._mods.Centre, new vec2(800 - 156, 300), step);
                    this._contributors.Centre = vec2.Lerp(this._contributors.Centre, new vec2(800 - 156, 360), step);
                } 
            }
        }
    }
}