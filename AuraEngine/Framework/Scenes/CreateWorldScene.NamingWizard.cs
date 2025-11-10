using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Framework.Scenes;

public sealed partial class CreateWorldScene
{
    private class NamingWizard : Wizard
    {
        private TextEntity _label = null!;
        
        public override void Update(IFrameEventArgs args)
        {
#if DEBUG
            if (GameStates.KeyInput.OnPress(Keys.R))
            {
                this.Extract().Foreach(s => { if (s != this) s.InstanceDestroy(args); });
                this.Start();
            }
#endif
        }
        public override void Start()
        {
            var surf = this.SceneData.SurfaceManager.Default;
            _label = new() { 
                Surface = surf,
                Text = Localization.CreateWizardNaming,
                Centre = surf.XY(0.5f, 0.15f),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
            };
            this.AddInstance(_label);
            SceneData.EasingManager.Create(60f, 0.0f, 1.0f).Run(s => _label.Alpha = s);

            base.Start();
        }
    }
}