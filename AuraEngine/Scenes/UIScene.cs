using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Diagnostics;
using AuraEngine.Framework;
using System.Drawing;
using System.Threading.Tasks;
using System.Xml.Serialization;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes
{
    public sealed partial class UIScene : Scene<IUISceneData>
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

            private MGShader? _shader;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.RenderShader();
            }
            private void RenderShader()
            {
                ISurface surf = this.SceneData.SurfaceManager.Paint;
                ShaderProduction<MGShader> prod = surf.AppendProduction(
                    new ShaderProduction<MGShader>(this.SceneData.ShaderManager.Create(Shaders.AnimInit))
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
        private class Paint : GameEntity<UISceneData>
        {
            private BoundShader _boundShader = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._boundShader = this.SceneData.ShaderManager.Create<BoundShader>();
            }

            private float _scale = 1.0f;
            private vec2 _delta = vec2.Zero;
            public vec2 CentrePosition { get; private set; }

            /// <summary>
            /// Computes target delta position based on current panel state.
            /// Right-side panels (Settings, Mods, Developer) → mirror moves left (-300, 100).
            /// Left-side panels (SelectWorld, CreateWorld) → mirror moves right (300, 100).
            /// Exit panel or no panel → center (0, 100).
            /// </summary>
            private vec2 ComputeTargetDelta()
            {
                // Right-side panels: mirror moves to left 25% area
                if (this.SceneData.IsSettingsOpen || this.SceneData.IsModsOpen || this.SceneData.IsDeveloperOpen)
                {
                    return new vec2(-300, 100f);
                }
                // Left-side panels: mirror moves to right 25% area
                if (this.SceneData.IsSelectWorldOpen || this.SceneData.IsCreateWorldOpen)
                {
                    return new vec2(300, 100f);
                }
                // Exit panel or no panel: center position
                return new vec2(0, 100f);
            }

            public override void Draw(IFrameEventArgs args)
            {
                if (!AssetLoadingStates.LightContentLoaded) return;
                var spb = GameStates.Global.SpriteBatch;
                float size = 192f;
                rect r = new(new vec2(400f, 0.21f * 480f) - new vec2(size / 2f, 0) + this._delta, new vec2(size));
                CentrePosition = r.Centre;
                spb.Draw(this.SceneData.SurfaceManager.Paint.RenderTarget!, r,
                    null, col.White, 0.0f, new vec2(size / 2f), vec2.One * this._scale, SpriteEffects.None, 0.5f, this._boundShader);
            }

            private float _shape = 0.0f;
            public override void Update(IFrameEventArgs args)
            {
                float alp = GameStates.Global.GameSettings.MasterAlpha;
                if (alp <= 0.99f) return;
                this._boundShader.Shape = this._shape;
                this._delta = vec2.Lerp(this._delta, this.ComputeTargetDelta(), args.TimeElapsed * 0.1f);
                this._shape = Lerp(this._shape, 1.0f, args.TimeElapsed * 0.1f);
                this._scale = Lerp(this._scale, 1f, args.TimeElapsed * 0.1f);
            }
        }
        private class BackgroundObject : GameEntity<UISceneData>
        {
            private MGShader _backAnim = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this._backAnim = this.SceneData.ShaderManager.Create(Shaders.AnimDivine);
            }

            /// <summary>
            /// Computes target offset based on current panel state.
            /// Right-side panels (Settings, Mods, Developer) → background shifts left (-300, 0).
            /// Left-side panels (SelectWorld, CreateWorld) → background shifts right (300, 0).
            /// Exit panel or no panel → center (0, 0).
            /// </summary>
            private vec2 ComputeTargetOffset()
            {
                // Right-side panels: background shifts left
                if (this.SceneData.IsSettingsOpen || this.SceneData.IsModsOpen || this.SceneData.IsDeveloperOpen)
                {
                    return new vec2(-300, 0);
                }
                // Left-side panels: background shifts right
                if (this.SceneData.IsSelectWorldOpen || this.SceneData.IsCreateWorldOpen)
                {
                    return new vec2(300, 0);
                }
                // Exit panel or no panel: center position
                return vec2.Zero;
            }

            private vec2 _currentOffset = vec2.Zero;

            public override void Draw(IFrameEventArgs args)
            {
                var spb = GameStates.Global.SpriteBatch;
                Texture2D[] backs = Textures.MainUIBackground;

                MGShader?[] shaders = new MGShader[backs.Length];
                shaders[0] = _backAnim;
                float intensity = 100f;
                float scale = 2.0f;
                float luminance = 1.0f;
                for (int i = backs.Length - 1; i >= 0; i--)
                {
                    vec2 position = this.Surface.XY(0.5f, 0.5f) + new vec2((MathF.Sin(args.SceneTime * 0.003f) + this._currentOffset.X / 150f) * intensity, 0.0f);
                    spb.Draw(
                        backs[i], position,
                        null, col.Lerp(col.Black, col.White, luminance), 0.0f, new vec2(backs[i].Width / 2f, backs[i].Height / 2f),
                        vec2.One * scale, SpriteEffects.None, 0.01f + i * 0.001f, shaders[i]
                    );
                    intensity *= 0.6f;
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                this._backAnim.TickSpeed = 1 / 32f;
                this._currentOffset = vec2.Lerp(this._currentOffset, this.ComputeTargetOffset(), args.TimeElapsed * 0.1f);
            }
        }
        private class IntoWorldEffect : GameObject<UISceneData>
        {
            /// <summary>
            /// First phase of effect. Takes 50 frames
            /// </summary>
            private void EffectStep0()
            {
                vec2 uv0 = this.SceneData.Paint.CentrePosition / new vec2(800f, 480f); 
                var seismic = new ShaderProduction<SeismicShader>(
                    this.SceneData.ShaderManager.Create<SeismicShader>()
                );
                this.SceneData.SurfaceManager.Default.AppendProduction(seismic);
                seismic.Shader.Radius = 0.63f;
                seismic.Shader.TickSpeed = 0.03f;
                seismic.Shader.Intensity = 4.7f;
                seismic.Shader.CentreUV = uv0;
                 
                var stepSample = this.SceneData.SurfaceManager.Default.AppendProduction(
                    new ShaderProduction<StepSampleShader>(
                        this.SceneData.ShaderManager.Create<StepSampleShader>()
                ));

                this.SceneData.EasingManager.Create(50f, 3f, 0f, EasingType.EaseOutQuad).Run(s =>
                    stepSample.Shader.Intensity = s
                );
                var rgbsplit = new ColorSplitProduction();
                this.SceneData.SurfaceManager.Default.AppendProduction(rgbsplit);
                SceneData.EasingManager.Create(50f, vec2.UnitX * 5e-3f, vec2.Zero, EasingType.Linear).Run(v => rgbsplit.OffsetUV = v);

                stepSample.Shader.FromIn = 0.5f;
                this.RunAfter(50, () => {
                    seismic.Dispose();
                    stepSample.Dispose();
                    rgbsplit.Dispose();
                });
            }
            private void EffectStep1()
            { 
                var colTransform = this.SceneData.SurfaceManager.Default.AppendProduction(
                    new ShaderProduction<ColorTransformShader>(
                        this.SceneData.ShaderManager.Create<ColorTransformShader>()
                ));
                this.SceneData.EasingManager.Create(134f, vec3.Zero, vec3.One * 1.04f, EasingType.EaseInOutQuad).Run(s =>
                    colTransform.Shader.Offset = s
                );
                this.SceneData.EasingManager.Create(140f, vec3.One, vec3.One * 2, EasingType.EaseInOutQuad).Run(s =>
                    colTransform.Shader.Factor = s
                );

                vec2 uv0 = this.SceneData.Paint.CentrePosition / new vec2(800f, 480f);
                vec2 delta = uv0 - vec2.One * 0.5f;

                var transform = this.SceneData.SurfaceManager.Default.AppendProduction(
                    new ShaderProduction<TransformShader>(
                        this.SceneData.ShaderManager.Create<TransformShader>()
                ));
                this.SceneData.EasingManager.Create(120f, 1.0f, 9.0f, EasingType.EaseInSine).Run(s =>
                    transform.Shader.Scale = s
                );
                this.SceneData.EasingManager.Create(120f, vec2.Zero, delta * 1.2f, EasingType.EaseOutCubic).Run(s =>
                    transform.Shader.Offset = s
                );

                var stepSample = this.SceneData.SurfaceManager.Default.AppendProduction(
                    new ShaderProduction<StepSampleShader>(
                        this.SceneData.ShaderManager.Create<StepSampleShader>()
                ));
                this.SceneData.EasingManager.Create(120f, 0.0f, 72f, EasingType.EaseInQuad).Run(s =>
                    stepSample.Shader.Intensity = s
                );
                stepSample.Shader.LightPosUV = vec2.One * 0.5f;

                this.RunAfter(140f, () => {
                    // dispose all render productions
                    colTransform.Dispose();
                    transform.Dispose();
                    stepSample.Dispose();
                });

                this.RunAfter(100f, () => {
                    // master alpha 1 -> 0
                    this.SceneData.EasingManager.Create(50f, 1f, 0f, EasingType.EaseOutQuad).Run(s =>
                        GameStates.Global.GameSettings.MasterAlpha = s
                    );
                });
            }
            /// <summary>
            /// Create and apply the into-world effect. Totally takes 200 frames to fade in. At 200 frame screen is black. 
            /// GameStates.Global.GameSettings.MasterAlpha will be set to 0.0f and not reset. You should manually reset it.
            /// </summary>
            public void ApplyEffect()
            {
                EffectStep0();
                this.RunAfter(50f, EffectStep1);
            }
            public override void Update(IFrameEventArgs args)
            {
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
                vec2 mouseLoc = this.Surface.GetMouseXY();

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
        private sealed class UISceneData : SceneData<UISurfaceManager, ComponentManager<UISceneData>>, IUISceneData, IImmData
        {
            private readonly UIScene _scene;

            public Controls Controls { get; private init; } = new();

            public PaintObject PaintObjects { get; init; }
            public Paint Paint { get; init; }
            public BackgroundObject Background { get; init; }
            public IntoWorldEffect IntoWorldEffect { get; } = new();
            public required DynamicSong BackgroundMusic { get; init; }
            public InputMethodManager IMM { get; } = new(false);

            /// <summary>
            /// Whether the settings panel is currently open.
            /// </summary>
            public bool IsSettingsOpen { get; set; } = false;

            /// <summary>
            /// Whether the select world panel is currently open.
            /// </summary>
            public bool IsSelectWorldOpen { get; set; } = false;

            /// <summary>
            /// Whether the create world panel is currently open.
            /// </summary>
            public bool IsCreateWorldOpen { get; set; } = false;

            /// <summary>
            /// Whether the mods panel is currently open.
            /// </summary>
            public bool IsModsOpen { get; set; } = false;

            /// <summary>
            /// Whether the developer panel is currently open.
            /// </summary>
            public bool IsDeveloperOpen { get; set; } = false;

            /// <summary>
            /// Whether the exit confirmation panel is currently open.
            /// </summary>
            public bool IsExitOpen { get; set; } = false;

            /// <summary>
            /// Whether any panel is currently open.
            /// </summary>
            public bool IsAnyPanelOpen => IsSettingsOpen || IsSelectWorldOpen || IsCreateWorldOpen || IsModsOpen || IsDeveloperOpen || IsExitOpen;

            public UISceneData(UIScene scene)
            {
                this._scene = scene;
                this.PaintObjects = new() { Surface = this.SurfaceManager.Paint };
                this.Paint = new() { Surface = this.SurfaceManager.Default };
                this.Background = new() { Surface = this.SurfaceManager.Default };
                // TO DO: add a render production to Default surface
                // Such as a shader production
                // and design the shader.
            }
        }
         
        public UIScene(IBackgroundMusicData sceneData)
        {
            this.Data = new UISceneData(this) { BackgroundMusic = sceneData.BackgroundMusic ?? throw new ResourceFaultException() };
            this.Data.EasingManager.Create(20f, 0f, 1f, EasingType.Linear).
                Run(s => GameStates.Global.GameSettings.MasterAlpha = s);
            this.Data.EasingManager.RunAfter(10, GC.Collect);
        }

        public override void Leave()
        {
            base.Leave();
            this.Data.BackgroundMusic?.Dispose();
        }

        public override void Update(GameTime args)
        { 
            base.Update(args);
        }
    }
}