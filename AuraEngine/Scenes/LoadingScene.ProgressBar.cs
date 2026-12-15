using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Audio;
using System;
using AuraEngine.Framework;

namespace AuraEngine.Scenes;

internal sealed partial class LoadingScene
{
    private class ProgressBar : GameEntity<ILoadingSceneData>, ILoadingProgressBar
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

        bool _endSceneTriggered = false;

        public override void Update(IFrameEventArgs args)
        {
            // if task is finished, change to the UI scene.
            if (this.SceneData.IsCompletedLoading)
            {
                this.Progress = 1.0f;
            }
            else
            {
                this.Progress = AssetLoadingStates.HeavyLoadingProgress;
            }

            this._position = Lerp(this._position, this.Progress, args.TimeElapsed * 0.1f);
            if (this._position < this.Progress) this._position += MathF.Min(args.TimeElapsed * 0.025f, this.Progress - this._position);
            if (this._position >= 1.0f - 1e-5f && !_endSceneTriggered)
            {
                _endSceneTriggered = true;
                this.PlayEffectChangeToUIScene();
            }
            if (this._position < 0.95f)
            {
                if (this.SceneData.BackgroundMusic is DynamicSong s && s.State == SoundState.Stopped)
                {
                    s.Play();
                }
            }
        }

        private void PlayEffectChangeToUIScene()
        {
            float value2 = 1.0f;
            if (this.SceneData.BackgroundMusic != null)
                this.SceneData.EasingManager.Create(19f, 1f, 0f).JumpTo(1f).Run(v =>
                    this.SceneData.BackgroundMusic.Volume = v);
            this.RunAfter(20f, () =>
            {
                this.RunFor(44f, (t) =>
                {
                    value2 -= t.TimeElapsed / 43f;
                    value2 = MathF.Max(value2, 0.0f);
                    GameStates.Global.GameSettings.MasterAlpha = MathF.Pow(value2, 0.667f);
                });
                if (this.SceneData.BackgroundMusic is DynamicSong s)
                {
                    s.SetPositionMs(41180f);
                }
                this.RunAfter(55f, () =>
                {
                    GameStates.ChangeScene(new UIScene(this.SceneData));
                });
                this.ApplyShaders(); 
            });
        }

        private void ApplyShaders()
        {
            if (!AssetLoadingStates.HeavyContentLoaded) return;

            vec2 uv = new(0.5f, 0.4f);
            var seismic = new ShaderProduction<SeismicShader>(
                this.SceneData.ShaderManager.Create<SeismicShader>()
            );
            this.Surface.AppendProduction(seismic);
            seismic.Shader.Radius = 0.23f;
            seismic.Shader.TickSpeed = 0.034f;
            seismic.Shader.Intensity = 2.7f;
            seismic.Shader.CentreUV = uv;

            var transform = new ShaderProduction<TransformShader>(
                this.SceneData.ShaderManager.Create<TransformShader>()
            );
            this.Surface.AppendProduction(transform);
            transform.Shader.CentreUV = uv;
            SceneData.EasingManager.Create(50f, 0f, 0.5f).Run(v => transform.Shader.BrimFade = v);
            SceneData.EasingManager.Create(50f, 1f, 1.2f, EasingType.EaseOutCubic).Run(v => transform.Shader.Scale = v);
            SceneData.EasingManager.Create(50f, 0f, 3f, EasingType.EaseOutCubic).Run(v => transform.Shader.Rotate = v);

            var stepSample = new ShaderProduction<StepSampleShader>(
                this.SceneData.ShaderManager.Create<StepSampleShader>()
            );
            this.Surface.AppendProduction(stepSample);
            stepSample.Shader.FromIn = 0.0f;
            SceneData.EasingManager.Create(50f, 0.0f, 0.75f, EasingType.EaseOutCubic).Run(v => stepSample.Shader.Intensity = v);

            var rgbsplit = new ColorSplitProduction();
            this.Surface.AppendProduction(rgbsplit);
            SceneData.EasingManager.Create(50f, vec2.Zero, vec2.UnitX * 5e-3f, EasingType.EaseOutCubic).Run(v => rgbsplit.OffsetUV = v);
        }
    }
}
