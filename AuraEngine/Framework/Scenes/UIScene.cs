using AuraEngine.AssetLoading;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace AuraEngine.Framework.Scenes
{
    public sealed class UIScene : Scene<IUISceneData>
    {
        private const int SIZE_SCALE = 16;
        private class UISurfaceManager : SurfaceManager
        {
            public ISurface Paint { get; private set; } = new Surface()
            {
                Name = "Paint",
                Priority = -1.0f,
                Sampler = SamplerState.PointClamp,
                Blend = BlendState.AlphaBlend,
                Size = SurfaceSize.Const(32 * SIZE_SCALE, 32 * SIZE_SCALE)
            };
            public UISurfaceManager()
            {
                this.Default.Size = SurfaceSize.AspectRatio(800, 480);
                this.Default.Sampler = SamplerState.AnisotropicClamp;
                this.Default.Blend = BlendState.AlphaBlend;
            }
        }

        private class PaintObject : GameEntity<UISceneData>
        {
            private float l0 = 0.0f;
            private float _t;

            private Shader? _shader;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.RenderShader();
            }
            private void RenderShader()
            {
                ISurface surf = this.SceneData.SurfaceManager.Paint;
                ShaderProduction<Shader> prod = surf.AppendProduction(
                    new ShaderProduction<Shader>(this.SceneData.ShaderManager.Create(Shaders.AnimInit))
                );
                this._shader = prod.Shader;
            }

            public override void Draw(IFrameEventArgs args)
            {
                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(Textures.LoadingDay, new vec2(16, 16) * SIZE_SCALE, col.White, 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingNight, new vec2(16, 16) * SIZE_SCALE, col.White * (1f - this.l0), 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingSun, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(this._t + MathF.PI * 0.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(2.5f, 2.5f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingMoon, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(this._t + MathF.PI * 1.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(3.5f, 3.5f), SIZE_SCALE, 0.0f);
            }

            public override void Update(IFrameEventArgs args)
            {
                float t = args.SceneTime / 128f;
                this._t = t;
                this.l0 = Clamp(0f, MathF.Sin(t) * 0.8f + 0.5f, 1f);
                if (this._shader != null) this._shader.Time = t;
            }
        }
        private const float _finalYDelta = 50f;
        private class Paint : GameEntity<UISceneData>
        {
            private BoundShader _boundShader = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._boundShader = this.SceneData.ShaderManager.Create<BoundShader>();
            }

            private float _yDelta = 0f;

            public override void Draw(IFrameEventArgs args)
            {
                if (!AssetLoadingStates.LightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch;
                float size = 192f;
                rect r = new(new vec2(400f, 0.21f * 480f) - new vec2(size / 2f, this._yDelta), new vec2(size));
                spb.Draw(this.SceneData.SurfaceManager.Paint.RenderTarget!, r,
                    null, col.White, 0.0f, new vec2(size / 2f), vec2.One, SpriteEffects.None, 0.5f, this._boundShader);
            }

            private float _shape = 0.0f;
            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                if (alp <= 0.99f) return;
                this._boundShader.Shape = this._shape;
                this._yDelta = Lerp(this._yDelta, _finalYDelta, args.TimeElapsed * 0.05f);
                this._shape = Lerp(this._shape, 1.0f, args.TimeElapsed * 0.125f);
            }
        }
        private class Controls : GameObject<UISceneData>
        {
            private bool _buttonInitialized = false;

            private Button? _playButton, _wikiButton, _settingsButton, _creditsButton;
            private Button[] _buttons = [];

            private bool _down = false;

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
                        child.InstanceDestroy();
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
        }

        private class Button(vec2 location, rect source) : ImageEntity<UISceneData>(Textures.MainUI)
        {
            private vec2 _location;
            private vec2 _size;
            private static readonly float _baseScale = 1.3333f;
            public override void Initialize(ISceneData data)
            {
                this._location = location;
                base.Initialize(data);
                this.Alpha = 0.0f;
                this.Scale = _baseScale;
                this._centre = this.Surface.XY(0.5f, 0.21f) - new vec2(0f, _finalYDelta - 96f);
                this.Source = source;
                this._size = source.Size * _baseScale;
            }

            public event EventHandler<IGameEventArgs>? LeftClick;
            private vec2 _centre;
            private col _color = col.Silver;
            private float _alpha = 0.0f;
            private float _scale = 1.5f;
            public override void Update(IFrameEventArgs args)
            {
                vec2 mouseLoc = this.Surface.GetMouseUV();

                float step = args.TimeElapsed * 0.15f;
                rect r = new(this._centre - this._size / 2f, this._size);
                bool contains = r.Contains(mouseLoc);
                if (contains && MouseSystem.IsLeftClick())
                {
                    LeftClick?.Invoke(this, args);
                }

                this._color = col.Lerp(this._color, contains ? col.White : new col(217, 217, 217), step);
                this._alpha = Lerp(this._alpha, 1.0f, step);
                this._centre = vec2.Lerp(this._centre, this._location, step);
                this._scale = Lerp(this._scale, contains ? _baseScale * 1.05f : _baseScale, step);

                this.Alpha = this._alpha;
                this.Color = this._color;
                this.Scale = this._scale;
                this.Centre = this._centre;
                base.Update(args);
            }
        }
        private sealed class UISceneData : SceneData<UISurfaceManager, ComponentManager<UISceneData>>, IUISceneData
        {
            private readonly UIScene _scene;
            public override float SceneTime => this._scene.SceneTime;

            public Controls AlphaModule { get; private init; } = new();

            public PaintObject PaintObjects { get; init; }
            public Paint Paint { get; init; }

            public UISceneData(UIScene scene)
            {
                this._scene = scene;
                this.PaintObjects = new() { Surface = this.SurfaceManager.Paint };
                this.Paint = new() { Surface = this.SurfaceManager.Default };
            }
        }

        public UIScene()
        {
            this.Data = new UISceneData(this);
        }

        public override void Update(GameTime args)
        {
            base.Update(args);
        }
    }
}