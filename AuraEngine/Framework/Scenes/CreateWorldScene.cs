using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace AuraEngine.Framework.Scenes
{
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
        private class NamingWizard : Wizard
        { 
            public override void Update(IFrameEventArgs args)
            { 
            }
            public override void Start()
            {
                base.Start();
            }
        }
        private class WizardManager : GameObject<ICreateWorldSceneData>
        {
            List<Wizard> _wizards = [];
            private int _currentWizardIndex = -1;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                _wizards.Add(new NamingWizard());
            }

            public override void Update(IFrameEventArgs args)
            {
                if (_currentWizardIndex == -1 || _wizards[_currentWizardIndex].State == WizardState.Completed)
                {
                    _currentWizardIndex++;
                    var target = _wizards[_currentWizardIndex];
                    this.AddInstance(target);
                    target.Start();
                }
                else if (_wizards[_currentWizardIndex].State == WizardState.Cancelled)
                {
                    _currentWizardIndex--;
                    var target = _wizards[_currentWizardIndex];
                    target.Reuse();
                    this.AddInstance(target);
                    target.Start();
                }
            }
        }

        private class CWSceneData : SceneData<SurfaceManager, ComponentManager<CWSceneData>>, ICreateWorldSceneData 
        {
            public WizardManager Wizard { get; set; } = new();
        }

        public CreateWorldScene()
        {
            this.Data = new CWSceneData();
        }
    }
}