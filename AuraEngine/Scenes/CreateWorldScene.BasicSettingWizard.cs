using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using AuraEngine.Framework;

namespace AuraEngine.Scenes;

public sealed partial class CreateWorldScene
{
    private class BasicSettingWizard : Wizard
    {
        private TextEntity _labelNaming = null!;
        private TextEntity _labelSeed = null!, _labelDifficulty = null!;
        private TextEntity _title = null!;
        private InputBox _boxNaming = null!, _boxSeed = null!;
        private DifficultyPanel _difficultyPanel = null!;
        private VertexButton<EmptyControlData, ICreateWorldSceneData> _createButton = null!, _returnButton = null!;

        private class DifficultyPanel : GameObject<ICreateWorldSceneData>
        {
            public WorldDifficulty Difficulty { get; private set; }
            private class DifficultyControlData : IControlData
            {
                public bool Enabled { get; set; } = false;
            }

            private VertexButton<DifficultyControlData, ICreateWorldSceneData>
                _explorer = null!, _balanced = null!, _challenger = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                var surf = this.SceneData.SurfaceManager.Default;
                vec2 del = surf.XY(0f, 0.02f);
                this._explorer = new([
                    del + surf.XY(0.26f, 0.55f),
                    del + surf.XY(0.245f, 0.595f),
                    del + surf.XY(0.26f, 0.64f),
                    del + surf.XY(0.41f, 0.64f),
                    del + surf.XY(0.41f, 0.55f)
                ])
                {
                    Surface = surf,
                    Centre = del + surf.XY(0.33f, 0.595f),
                    Scale = 0.75f,
                    DefaultBoundColor = new col(0.3f, 0.3f, 0.3f),
                    Color = new col(0.4f, 0.7f, 1.0f),
                    BackgroundColor = new col(0.1f, 0.1f, 0.2f),
                    Text = MenuLocalization.WorldDifficultyExplorer
                };
                this.AddInstance(this._explorer);

                this._balanced = new([
                    del + surf.XY(0.42f, 0.55f),
                    del + surf.XY(0.42f, 0.64f),
                    del + surf.XY(0.58f, 0.64f),
                    del + surf.XY(0.58f, 0.55f)
                ])
                {
                    Surface = surf,
                    Centre = del + surf.XY(0.5f, 0.595f),
                    Scale = 0.75f,
                    DefaultBoundColor = new col(0.3f, 0.3f, 0.3f),
                    Color = new col(0.5f, 1.0f, 0.6f),
                    BackgroundColor = new col(0.1f, 0.2f, 0.1f),
                    Text = MenuLocalization.WorldDifficultyBalanced
                };
                this.AddInstance(this._balanced);

                this._challenger = new([
                    del + surf.XY(0.74f, 0.55f),
                    del + surf.XY(0.755f, 0.595f),
                    del + surf.XY(0.74f, 0.64f),
                    del + surf.XY(0.59f, 0.64f),
                    del + surf.XY(0.59f, 0.55f)
                ])
                {
                    Surface = surf,
                    Centre = del + surf.XY(0.67f, 0.595f),
                    Scale = 0.75f,
                    DefaultBoundColor = new col(0.3f, 0.3f, 0.3f),
                    Color = new col(1.0f, 0.6f, 0.4f),
                    BackgroundColor = new col(0.2f, 0.1f, 0.1f),
                    Text = MenuLocalization.WorldDifficultyChallenger
                };
                this.AddInstance(this._challenger);
                this._balanced.ControlData.Enabled = true;
                this._balanced.LeftClick += this.BalancedDifficultyConfirm;
                this._explorer.LeftClick += this.SideDifficultyConfirm;
                this._challenger.LeftClick += this.SideDifficultyConfirm;
            }
            private void SideDifficultyConfirm(object obj, IControlEventArgs<DifficultyControlData> args)
            {
                args.ControlData.Enabled ^= true;
                this._balanced.ControlData.Enabled = !this._explorer.ControlData.Enabled && !this._challenger.ControlData.Enabled;
            }
            private void BalancedDifficultyConfirm(object obj, IControlEventArgs<DifficultyControlData> args)
            {
                args.ControlData.Enabled = true;
                this._explorer.ControlData.Enabled = false;
                this._challenger.ControlData.Enabled = false;
            }
            private void ApplyDifficultyColor(IFrameEventArgs args)
            {
                VertexButton<DifficultyControlData, ICreateWorldSceneData>[] buttons = [
                    this._explorer, this._balanced, this._challenger
                ];
                for (int i = 0; i <= 2; i++)
                {
                    col c = new col(i == 2 ? 0.23f : 0.1f, i == 1 ? 0.18f : 0.07f, i == 0 ? 0.333f : 0.1f);
                    buttons[i].BackgroundColor = col.Lerp(buttons[i].BackgroundColor, c * (buttons[i].ControlData.Enabled ? 3f : 1f), args.TimeElapsed * 0.15f);
                }
            }

            public override void Update(IFrameEventArgs args)
            {
                this.ApplyDifficultyColor(args);
                this.Difficulty =
                    (this._explorer.ControlData.Enabled ? WorldDifficulty.Explorer : 0) |
                    (this._challenger.ControlData.Enabled ? WorldDifficulty.Challenger : 0);
            }
        }

        private void WriteConfig()
        {
            this.SceneData.CreateConfig.WorldName = this._boxNaming.Text;

            if (this._boxSeed.Text.IsNullOrEmpty())
            {
                unchecked
                {
                    this.SceneData.CreateConfig.Seed = (SeedType)DateTime.Now.Ticks * 998244353UL;
                }
            }
            else if (SeedType.TryParse(this._boxSeed.Text, out SeedType seed))
            {
                this.SceneData.CreateConfig.Seed = seed;
            }
            else
            {
                this.SceneData.CreateConfig.Seed = (SeedType)this._boxSeed.Text.GetHashCode();
            }

            this.SceneData.CreateConfig.Difficulty = this._difficultyPanel.Difficulty;
        }

        public override void Update(IFrameEventArgs args)
        {
#if DEBUG
            if (GameStates.KeyInput.Hold(Keys.LeftShift) && GameStates.KeyInput.OnPress(Keys.R))
            {
                this.Extract().Foreach(s => { if (s != this) s.InstanceDestroy(args); });
                this.Start();
            }
#endif
            if (GameStates.KeyInput.OnPress(Keys.Enter) && GameStates.GameOnFocus)
            {
                for (int i = 0; i < this._boxs.Count; i++)
                {
                    if (!this._boxs[i].IsFocused) continue;
                    this._boxs[i].OffFocus();
                    if (i + 1 < this._boxs.Count)
                        this._boxs[i + 1].OnFocus();
                    break;
                }
            }
            this._labelDifficulty.Text = MenuLocalization.CreateWizardDifficulty + ": " + this._difficultyPanel.Difficulty switch
            {
                WorldDifficulty.Balanced => MenuLocalization.WorldDifficultyBalanced,
                WorldDifficulty.Explorer => MenuLocalization.WorldDifficultyExplorer,
                WorldDifficulty.Challenger => MenuLocalization.WorldDifficultyChallenger,
                WorldDifficulty.Insane => MenuLocalization.WorldDifficultyInsane,
                _ => "?"
            };
            this.WriteConfig();
        }
        private readonly List<InputBox> _boxs = [];
        public override void AddInstance(IGameObject subObject)
        {
            base.AddInstance(subObject);
            if (subObject is InputBox ib)
            {
                this._boxs.Add(ib);
            }
        }
        public override void Start()
        {
            var surf = this.SceneData.SurfaceManager.Default;
            this.SceneData.EasingManager.Create(60f, col.Black.ToVector3(), new(0.25f, 0.15f, 0.125f), EasingType.EaseOutQuad)
                .Run(s => surf.BackgroundColor = new col(s));

            this._title = new()
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardTitle,
                Centre = surf.XY(0.5f, 0.08f),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
            };
            this.AddInstance(this._title);

            this._labelNaming = new()
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardNaming,
                Centre = surf.XY(0.25f, 0.15f),
                Anchor = vec2.Zero,
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.666f
            };
            this.AddInstance(this._labelNaming);

            this._boxNaming = new()
            {
                Surface = surf,
                Bound = new rect(surf.XY(0.26f, 0.215f), surf.XY(0.74f - 0.26f, 0.075f)),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.7f
            };
            this.AddInstance(this._boxNaming);

            this._labelSeed = new()
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardSeed,
                Centre = surf.XY(0.25f, 0.32f),
                Anchor = vec2.Zero,
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.666f
            };
            this.AddInstance(this._labelSeed);

            this._boxSeed = new()
            {
                Surface = surf,
                Bound = new rect(surf.XY(0.26f, 0.385f), surf.XY(0.74f - 0.26f, 0.075f)),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.7f
            };
            this.AddInstance(this._boxSeed);

            this._labelDifficulty = new()
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardDifficulty,
                Centre = surf.XY(0.25f, 0.5f),
                Anchor = vec2.Zero,
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 1f,
                Scale = 0.666f
            };
            this.AddInstance(this._labelDifficulty);

            this._difficultyPanel = new();
            this.AddInstance(this._difficultyPanel);

            this._createButton = new([
                surf.XY(0.2f, 0.89f),
                surf.XY(0.2f, 0.97f),
                surf.XY(0.49f, 0.97f),
                surf.XY(0.5f, 0.89f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardConfirm,
                Scale = 0.75f,
                BackgroundColor = col.Black
            };
            this.AddInstance(this._createButton);

            this._returnButton = new([
                surf.XY(0.8f, 0.89f),
                surf.XY(0.8f, 0.97f),
                surf.XY(0.5f, 0.97f),
                surf.XY(0.51f, 0.89f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.CreateWizardReturn,
                Scale = 0.75f,
                BackgroundColor = col.Black
            };
            this.AddInstance(this._returnButton);

            this._returnButton.LeftClick += InteractHelper.ReturnToMenu;
            this._createButton.LeftClick += InteractHelper.CreateWorldConfirm;

            base.Start();
        }
    }
}