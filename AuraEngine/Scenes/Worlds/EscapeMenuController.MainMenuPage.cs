using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System;
using System.Net;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        private class MainMenuPage : EscapePage
        {
            private TextEntity<IWorldSceneData> _labelTitle = null!;
            private VertexButton<IWorldSceneData>
                _resumeGame = null!,
                _quests = null!, _statistic = null!,
                _options = null!, _map = null!,
                _quit = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                var surf = this.Surface;
                this._labelTitle = new()
                {
                    Surface = surf,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                };
                this.AddInstance(this._labelTitle);

                this._resumeGame = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuResume,
                    Color = col.White,
                    ClickedBoundColor = new(0.7f, 0.9f, 0.55f),
                    DefaultBoundColor = new(0.25f, 0.25f, 0.25f),
                    MouseOnBoundColor = new(0.5f, 0.5f, 0.5f),
                    BackgroundColor = new(0.15f, 0.1f, 0.1f),
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                };
                this.AddInstance(this._resumeGame);
                IVertexButtonStyle buttonStyle = this._resumeGame;

                this._quests = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuQuests,
                };
                this._quests.ApplyStyle(buttonStyle);
                this.AddInstance(this._quests);

                this._statistic = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuStatistic,
                };
                this._statistic.ApplyStyle(buttonStyle);
                this.AddInstance(this._statistic);

                this._options = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuOptions,
                };
                this._options.ApplyStyle(buttonStyle);
                this.AddInstance(this._options);

                this._map = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuMap,
                };
                this._map.ApplyStyle(buttonStyle);
                this.AddInstance(this._map);

                this._quit = new()
                {
                    Surface = surf,
                    Text = MenuLocalization.EscapeMenuQuitToMenu,
                };
                this._quit.ApplyStyle(buttonStyle);
                this.AddInstance(this._quit);

                this.ApplyButtonEvents();
            }

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }
            private record UISceneMusic(DynamicSong BackgroundMusic) : IBackgroundMusicData { }

            private void ApplyButtonEvents()
            {
                this._resumeGame.LeftClick += this._resumeGame_LeftClick;
                this._quit.LeftClick += this._quit_LeftClick;
            }

            private void _quit_LeftClick(IGameObject sender, IControlEventArgs<EmptyControlData> args)
            {
                _quit.InteractEnabled = false;
                DynamicSong ins = null!;
                var em = sender.SceneData.EasingManager;
                this.SceneData.SyncInteractManager.InitiativeInteracter.SaveWorld();
                Task g = Task.Run(() =>
                {
                    DynamicSongFactory _introMusicFactory = new(Musics.MusicHeavenAwaits);
                    ins = _introMusicFactory.CreateInstance();
                    ins.SetPosition(41180f);
                    ins.Volume = 0.0f;
                    ins.Play();
                });

                em.Create(30f, 1.0f, 0.0f).Run(s => GameStates.Global.GameSettings.MasterAlpha = s).RunAfterDestroyed((_, _) =>
                {
                    em.RunWhen(_ => g.IsCompleted, () =>
                    {
                        ins.SetPosition(41740f);
                        em.Create(20f, 0.0f, 1.0f)
                          .Run(s => ins.Volume = s)
                          .RunAfterDestroyed((_, _) =>
                               GameStates.ChangeScene(
                                   new UIScene(new UISceneMusic(ins))
                          ));
                    });
                });
            }

            private void _resumeGame_LeftClick(IGameObject obj, IControlEventArgs<EmptyControlData> args)
            {
                _quit.InteractEnabled = false;
                this.MoveBack(new FrameEventArgs(args.SceneTime, 0.0f));
            }

            public override void Draw(IFrameEventArgs args)
            {
            }

            private vec2 _oldResolution = vec2.Zero;

            private void ResetPage(vec2 resolution)
            {
                this._oldResolution = resolution;
                var surf = this.Surface;
                vec2 c = resolution / new vec2(960, 640);
                float scale = MathF.Max(1f, MathF.Min(c.X, c.Y));

                foreach (var control in this.Extract())
                {
                    if (control is VertexButton<IWorldSceneData> bt)
                        bt.Scale = scale * 0.75f;
                }

                this._labelTitle.Centre = surf.XY(0.5f, 0.1f);
                this._labelTitle.Scale = scale;

                vec2 c2 = surf.XY(0.5f, 0.45f);
                vec2 delta0 = new vec2(200, 23) * scale;
                float moveY = (delta0.Y * 2.4f + 4f);
                vec2 c1 = c2 - moveY * vec2.UnitY;

                this._resumeGame.Bounds = [
                    delta0 * vec2.Quadrant1 + c1, delta0 * vec2.Quadrant2 + c1,
                    delta0 * vec2.Quadrant3 + c1, delta0 * vec2.Quadrant4 + c1
                ];
                vec2 delta1 = delta0 * new vec2(0.48f, 1.0f);
                vec2 moveL = -vec2.UnitX * (delta0.X * 0.52f);
                vec2 moveR = -moveL;

                this._quests.Bounds = [
                    delta1 * vec2.Quadrant1 + c2 + moveL, delta1 * vec2.Quadrant2 + c2 + moveL,
                    delta1 * vec2.Quadrant3 + c2 + moveL, delta1 * vec2.Quadrant4 + c2 + moveL
                ];

                this._statistic.Bounds = [
                    delta1 * vec2.Quadrant1 + c2 + moveR, delta1 * vec2.Quadrant2 + c2 + moveR,
                    delta1 * vec2.Quadrant3 + c2 + moveR, delta1 * vec2.Quadrant4 + c2 + moveR
                ];

                vec2 c3 = c2 + moveY * vec2.UnitY;

                this._options.Bounds = [
                    delta1 * vec2.Quadrant1 + c3 + moveL, delta1 * vec2.Quadrant2 + c3 + moveL,
                    delta1 * vec2.Quadrant3 + c3 + moveL, delta1 * vec2.Quadrant4 + c3 + moveL
                ];

                this._map.Bounds = [
                    delta1 * vec2.Quadrant1 + c3 + moveR, delta1 * vec2.Quadrant2 + c3 + moveR,
                    delta1 * vec2.Quadrant3 + c3 + moveR, delta1 * vec2.Quadrant4 + c3 + moveR
                ];

                vec2 c4 = c3 + moveY * vec2.UnitY;

                this._quit.Bounds = [
                    delta0 * vec2.Quadrant1 + c4, delta0 * vec2.Quadrant2 + c4,
                    delta0 * vec2.Quadrant3 + c4, delta0 * vec2.Quadrant4 + c4
                ];
            }

            public override void Update(IFrameEventArgs args)
            {
                if (GameStates.KeyInput.OnPress(Keys.R) && GameStates.KeyInput.Hold(Keys.LeftControl))
                {
                    this.Extract().Foreach(s =>
                    {
                        if (s != this)
                            s.InstanceDestroy(args);
                    });
                    this._oldResolution = vec2.Zero;
                    this.Initialize(this.SceneData);
                }

                this._labelTitle.Text = this.SceneData.SyncInteractManager.TimeFlow ?
                    MenuLocalization.EscapeMenuTitleTimeFlow : MenuLocalization.EscapeMenuTitleTimePause;

                var surf = this.Surface;
                vec2 resolution = this.Surface.XY(1f, 1f);
                if (resolution != this._oldResolution)
                {
                    this.ResetPage(resolution);
                }
            }

            public override void Activate(IEscapePageActivateArgs args)
            {
            }


            public override void MoveBack(IFrameEventArgs args)
            {
                this.InstanceDestroy(args);
            }
        }
    }
}
