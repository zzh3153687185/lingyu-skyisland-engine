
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
        const int SIZE_SCALE = 16;
        public class LoadingSurfaces : SurfaceManager
        {
            public ISurface Paint { get; private set; } = new Surface() { 
                Name = "Paint", 
                Priority = -1.0f,
                Sampler = SamplerState.PointClamp,
                Blend = BlendState.AlphaBlend,
                Size = SurfaceSize.Const(32 * SIZE_SCALE, 32 * SIZE_SCALE)
            };
        }
        private class PaintObject : GameEntity<LoadingSceneData>
        {
            float l0 = 0.0f;
            float _t;

            Shader? _shader;

            private void RenderShader()
            {
                ISurface surf = this.SceneData.SurfaceManager.Paint;
                ShaderProduction<Shader> prod = surf.AppendProduction(
                    new ShaderProduction<Shader>(this.SceneData.ShaderManager.Create(Shaders.AnimInit))
                );
                _shader = prod.Shader;
            }

            public override void Draw(IFrameEventArgs args)
            {
                if (!IsLightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch; 
                spb.Draw(Textures.LoadingDay, new vec2(16, 16) * SIZE_SCALE, col.White, 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingNight, new vec2(16, 16) * SIZE_SCALE, col.White * (1f - l0), 0.0f, new(16f, 16f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingSun, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(_t + MathF.PI * 0.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(2.5f, 2.5f), SIZE_SCALE, 0.0f);
                spb.Draw(Textures.LoadingMoon, new vec2(16, 16 * 3) * SIZE_SCALE + Polar((AngleDeg(_t + MathF.PI * 1.5f) % 360f - 180f) * 0.42f - 90f, 43f * SIZE_SCALE), col.White, 0.0f, new(3.5f, 3.5f), SIZE_SCALE, 0.0f);
            }

            bool _shaderInitialized;

            public override void Update(IFrameEventArgs args)
            {
                if (!_shaderInitialized && IsLightContentLoaded)
                {
                    RenderShader();
                    _shaderInitialized = true;
                }
                float t = args.SceneTime / 129f;
                _t = t;
                l0 = Clamp(0f, MathF.Sin(t) * 0.8f + 0.5f, 1f);
                if(_shader != null) _shader.Time = t;
            }
        }
        private class Paint : GameEntity<LoadingSceneData>
        {
            public override void Draw(IFrameEventArgs args)
            {
                if (!IsLightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch;
                float size = this.Surface.XY(0, 0.4f).Y;
                spb.Draw(this.SceneData.SurfaceManager.Paint.RenderTarget!,
                    new rect(this.Surface.XY(0.5f, 0.21f) - new vec2(size / 2f, 0),
                    new vec2(size)), col.White);
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }
        private class ProgressBar : GameEntity<LoadingSceneData>, ILoadingProgressBar
        {
            float _position = 0.0f;
            public float Progress { get; set; } = 0.0f;

            public override void Draw(IFrameEventArgs args)
            {
                if (!IsLightContentLoaded) return;
                float h = 0.8f;
                float width = this.Surface.XY(0, 0.015f).Y;
                float len = width * 42f;
                vec2 c = this.Surface.XY(0.5f, h);
                vec2 d = new vec2(len / 2f, 0);
                DrawingUtil.DrawLine(
                    c - d, vec2.Lerp(c - d, c + d, _position),
                    width, col.White, 0.0f, Textures.PixUnit
                );                
                DrawingUtil.DrawLine(
                    c - d, c + d,
                    width, col.Silver, 0.0f, Textures.PixUnit
                );
            }

            public override void Update(IFrameEventArgs args)
            {
                _position = Lerp(_position, Progress, args.TimeElapsed * 0.125f);
                if (_position < Progress) _position += MathF.Min(args.TimeElapsed * 0.05f, Progress - _position);
                if(_position >= 1.0f - 1e-5f)
                { 
                    GameStates.ChangeScene(new UIScene());
                }
            }
        }

        private sealed class LoadingSceneData : SceneData<LoadingSurfaces, ComponentManager<LoadingSceneData>>, ILoadingSceneData
        {
            private LoadingScene _scene;

            public override float SceneTime => _scene.SceneTime;

            public int LoadPhase => _scene.LoadPhase;
            public int LoadTotal => _scene.LoadTotal; 

            public PaintObject PaintObjects { get; init; } 
            public Paint Paint { get; init; } 
            public ProgressBar ProgressBar { get; init; }

            ILoadingProgressBar ILoadingSceneData.ProgressBar => this.ProgressBar;

            public LoadingSceneData(LoadingScene scene)
            {
                _scene = scene;
                PaintObjects = new() { Surface = SurfaceManager.Paint };
                Paint = new() { Surface = SurfaceManager.Default };
                ProgressBar = new() { Surface = SurfaceManager.Default };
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
         
        private float _time = 0.0f; 

        void UpdateAnimation(GameTime args)
        {
            _time += (float)args.ElapsedGameTime.TotalMilliseconds;

        }

        public override void Update(GameTime args)
        { 
            if (IsLightContentLoaded) UpdateAnimation(args);
            // if task is finished, change to the UI scene.
            if (this._loadingTask.IsCompleted)
            {
                this.Data.ProgressBar.Progress = 1.0f;
            }
            base.Update(args);
        }
    }
}
