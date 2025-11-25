using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using AuraEngine.Framework;

namespace AuraEngine.Scenes;

public sealed partial class CreateWorldScene : Scene<ICreateWorldSceneData>
{
    private enum WizardState
    {
        BeforeRun = 0, Running = 1, Completed = 2, Cancelled = 3
    }
    private abstract class Wizard : GameObject<ICreateWorldSceneData>
    {
        public WizardState State { get; protected set; } = WizardState.BeforeRun;

        public override void Reuse()
        {
            this.State = WizardState.BeforeRun;
            base.Reuse();
        }
        public virtual void Start()
        {
            this.State = WizardState.Running;
        }
    }
    private class WizardManager : GameObject<ICreateWorldSceneData>
    {
        List<Wizard> _wizards = [];
        private int _currentWizardIndex = -1;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            _wizards.Add(new BasicSettingWizard());
        }

        public override void Update(IFrameEventArgs args)
        {
            if (_currentWizardIndex == -1 || _wizards[_currentWizardIndex].State == WizardState.Completed)
            {
                if(_currentWizardIndex >= 0)
                    _wizards[_currentWizardIndex].InstanceDestroy(args);
                _currentWizardIndex++;
                var target = _wizards[_currentWizardIndex];
                this.AddInstance(target);
                target.Start();
            }
            else if (_wizards[_currentWizardIndex].State == WizardState.Cancelled)
            {
                _wizards[_currentWizardIndex].InstanceDestroy(args);
                _currentWizardIndex--;
                var target = _wizards[_currentWizardIndex];
                target.Reuse();
                this.AddInstance(target);
                target.Start();
            }
        }
    }

    private class CWSurfaceManager : SurfaceManager
    {
        public CWSurfaceManager()
        {
            this.Default.Size = SurfaceSize.AspectRatio(800, 480); 
            this.Default.Blend = BlendState.AlphaBlend;
            this.Default.Sampler = SamplerState.AnisotropicClamp;
        }
    }

    public class CreateWorldConfig
    {
        public string WorldName { get; set; } = string.Empty;
        public SeedType Seed { get; set; } 
        public WorldDifficulty Difficulty { get; set; } 
    }

    private class CWSceneData : SceneData<CWSurfaceManager, ComponentManager<CWSceneData>>, ICreateWorldSceneData 
    {
        public WizardManager Wizard { get; set; } = new();
        public InputMethodManager IMM { get; } = new(true);

        public CreateWorldConfig CreateConfig { get; set; } = new();
    }

    public CreateWorldScene()
    {
        this.Data = new CWSceneData();
        this.Data.EasingManager.Create(50f, 0f, 1f)
            .Run(s => GameStates.Global.GameSettings.MasterAlpha = s);
    }
}