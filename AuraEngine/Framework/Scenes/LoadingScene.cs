
using AuraEngine.AssetLoading;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Threading.Tasks;

namespace AuraEngine.Framework.Scenes
{
    [MainScene]
    internal sealed partial class LoadingScene : Scene<ILoadingSceneData>
    {
        private const int SIZE_SCALE = 16;
        public class LoadingSurfaces : SurfaceManager
        {
            public ISurface Paint { get; private set; } = new Surface()
            {
                Name = "Paint",
                Priority = -1.0f,
                Sampler = SamplerState.PointClamp,
                Blend = BlendState.AlphaBlend,
                Size = SurfaceSize.Const(32 * SIZE_SCALE, 32 * SIZE_SCALE)
            };

            public LoadingSurfaces()
            {
                Default.Sampler = SamplerState.AnisotropicClamp;
            }
        }
        private class PaintObject : GameEntity<LoadingSceneData>
        {
            private float l0 = 0.0f;
            private float _t;

            private Shader? _shader;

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
                if (!AssetLoadingStates.LightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(Textures.LoadingDay, new vec2(16, 16) * SIZE_SCALE, col.White, 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingNight, new vec2(16, 16) * SIZE_SCALE, col.White * (1f - this.l0), 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingSun, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(this._t + MathF.PI * 0.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(2.5f, 2.5f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingMoon, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(this._t + MathF.PI * 1.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(3.5f, 3.5f), SIZE_SCALE, 0.0f);
            }

            private bool _shaderInitialized;

            public override void Update(IFrameEventArgs args)
            {
                if (!this._shaderInitialized && AssetLoadingStates.LightContentLoaded)
                {
                    this.RenderShader();
                    this._shaderInitialized = true;
                }
                float t = args.SceneTime / 64f;
                this._t = t;
                this.l0 = Clamp(0f, MathF.Sin(t) * 0.8f + 0.5f, 1f);
                if (this._shader != null) this._shader.Time = t;
            }
        }
        private class Paint : GameEntity<LoadingSceneData>
        {
            public override void Draw(IFrameEventArgs args)
            {
                if (!AssetLoadingStates.LightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch;
                float size = this.Surface.XY(0, 0.4f).Y;
                rect r = new(this.Surface.XY(0.5f, 0.21f) - new vec2(size / 2f, 0), new vec2(size));
                spb.Draw(this.SceneData.SurfaceManager.Paint.RenderTarget!, r,
                    null, col.White, 0.0f, new vec2(size / 2f), vec2.One, SpriteEffects.None, 0.5f);
                var vertexs = r.GetVertexs();
                for (int i = 0; i <= 3; i++)
                {
                    vec2 v1 = vertexs[i], v2 = vertexs[(i + 1) % 4];
                    DrawingUtil.DrawLine(v1, v2, size / 70f, col.White, 0.5f, Textures.PixUnit);
                }
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
        private class Background : GameEntity<LoadingSceneData>, ILoadingProgressBar
        {
            private Shader? _back;
            public float Progress { get; set; } = 0.0f;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.RunWhen((x) => AssetLoadingStates.LightContentLoaded, () =>
                {
                    this._back = this.SceneData.ShaderManager.Create(Shaders.AnimInitBack);
                });
            }

            public override void Draw(IFrameEventArgs args)
            {
                if (this._back == null) return;
                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(
                    Textures.PixUnit, new rect(vec2.Zero, this.Surface.XY(1f, 1f)), null,
                    col.White, 0.0f,
                    vec2.Zero, vec2.One,
                    SpriteEffects.None, 0.0f,
                    this._back
                );
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this._back != null) this._back.Time = args.SceneTime / 64f;
            }
        }
        private class ProgressBar : GameEntity<LoadingSceneData>, ILoadingProgressBar
        {
            private float _position = 0.0f;
            public float Progress { get; set; } = 0.0f;

            public override void Draw(IFrameEventArgs args)
            {
                if (!AssetLoadingStates.LightContentLoaded) return;
                float h = 0.8f;
                float width = this.Surface.XY(0, 0.015f).Y;
                float len = width * 42f;
                vec2 c = this.Surface.XY(0.5f, h);
                vec2 d = new(len / 2f, 0);
                DrawingUtil.DrawLine(
                    c - d, vec2.Lerp(c - d, c + d, this._position),
                    width, col.White, 0.5f, Textures.PixUnit
                );
                DrawingUtil.DrawLine(
                    c - d, c + d,
                    width, col.Silver, 0.45f, Textures.PixUnit
                );
            }

            float _masterAlpha = 1.0f;

            public override void Update(IFrameEventArgs args)
            {
                this._position = Lerp(this._position, this.Progress, args.TimeElapsed * 0.1f);
                if (this._position < this.Progress) this._position += MathF.Min(args.TimeElapsed * 0.025f, this.Progress - this._position);
                if (this._position >= 1.0f - 1e-5f)
                {
                    _masterAlpha -= args.TimeElapsed / 20f;
                    GameStates.Global.GameSettings.MasterAlpha = _masterAlpha;
                    if (_masterAlpha <= 0)
                    {
                        GameStates.ChangeScene(new UIScene());
                    }
                }
            }
        }

        private class LoadingText : TextEntity<LoadingSceneData>
        {
            public override void Update(IFrameEventArgs args)
            {
                this.Visible = AssetLoadingStates.LightContentLoaded;
                this.Font = Fonts.Unifont;
                this.Text = AssetLoadingStates.LoadingInfo;
                this.Centre = this.Surface.XY(0.5f, 0.72f);
                this.Scale = this.Surface.XY(0f, 0.8f / 480f).Y;
                this.Depth = 0.45f;
            }
        }
        
        private class LoadingTip : TextEntity<LoadingSceneData>
        {
            float _scale = 1.0f;
            public LoadingTip()
            {
                this.Text = "Tips: " + Localization.LoadingTips0;
            }
            public override void Update(IFrameEventArgs args)
            {
                if (GameStates.KeyInput.OnPress(Input.KeyIdentity.Alternate))
                {
                    this.Text = "Tips: " + RandIn(
                        Localization.LoadingTips1, Localization.LoadingTips2
                    );
                    _scale = 1.15f;
                }
                _scale = Lerp(_scale, 1.0f, 0.15f * args.TimeElapsed);
                this.Visible = AssetLoadingStates.LightContentLoaded;
                this.Font = Fonts.Unifont;
                this.Centre = this.Surface.XY(0.05f, 0.9f);
                this.Anchor = vec2.Zero;
                this.Depth = 0.45f;
                this.Scale = _scale * this.Surface.XY(0f, 0.666f / 480f).Y;
            }
        }

        private sealed class LoadingSceneData : SceneData<LoadingSurfaces, ComponentManager<LoadingSceneData>>, ILoadingSceneData
        {
            private readonly LoadingScene _scene;

            public override float SceneTime => this._scene.SceneTime;

            public int LoadPhase => this._scene.LoadPhase;
            public int LoadTotal => this._scene.LoadTotal;

            public PaintObject PaintObjects { get; init; }
            public Paint Paint { get; init; }
            public ProgressBar ProgressBar { get; init; }
            public Background Back { get; init; }
            public LoadingText Text { get; init; }
            public LoadingTip Tip { get; init; }

            ILoadingProgressBar ILoadingSceneData.ProgressBar => this.ProgressBar;

            public LoadingSceneData(LoadingScene scene)
            {
                this._scene = scene;
                this.PaintObjects = new() { Surface = this.SurfaceManager.Paint };
                this.Paint = new() { Surface = this.SurfaceManager.Default };
                this.ProgressBar = new() { Surface = this.SurfaceManager.Default };
                this.Back = new() { Surface = this.SurfaceManager.Default };
                this.Tip = new() { Surface = this.SurfaceManager.Default };
                this.Text = new() { Surface = this.SurfaceManager.Default };
            }
        }
        private int LoadPhase => GameStates.InitializeData.InitializedMethodCount;
        private int LoadTotal => GameStates.InitializeData.InitializeMethods?.Count ?? 1;

        private readonly Task _loadingTask;

        public LoadingScene()
        {
            this.Data = new LoadingSceneData(this);
            this._loadingTask = Task.Run(GameStates.InitializeContent);
        }

        public override void Update(GameTime args)
        {
            // if task is finished, change to the UI scene.
            if (this._loadingTask.IsCompleted)
            {
                this.Data.ProgressBar.Progress = 1.0f;
            }
            base.Update(args);
        }
    }
}
