using AuraEngine.AssetLoading;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System.Net.NetworkInformation;
using System.Transactions;

namespace AuraEngine.Framework.Scenes;

public sealed partial class CreateWorldScene
{
    private class NamingWizard : Wizard
    {
        private class InputBox : TextEntity<ICreateWorldSceneData>
        {  
            protected vec2 CursorPlace { get; private set; } 

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                this.SceneData.IMM.OpenInputMethod();
            }

            public override void Update(IFrameEventArgs args)
            {
                this.CursorPlace = this.Centre;
                this.SceneData.IMM.MoveInputMethod(this.CursorPlace.ToPoint());
                base.Update(args);
            }
        }

        private TextEntity _label = null!;
        private InputBox _box = null!;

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

            _box = new()
            {
                Surface = surf,
                Centre = surf.XY(0.3f, 0.25f),
                ShadowColor = new col(0.1f, 0.1f, 0.1f),
                ShadowOffset = vec2.One * 2f,
                Anchor = vec2.Zero
            };
            this.AddInstance(_box);

            base.Start();
        }
    }
}