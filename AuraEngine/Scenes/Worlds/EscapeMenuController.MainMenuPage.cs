using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System.Reflection.Emit;
using static System.Net.Mime.MediaTypeNames;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        private class MainMenuPage : EscapePage
        {
            TextEntity<IWorldSceneData> _labelTitle = null!;
            VertexButton<IWorldSceneData> _resumeGame = null!, _continue = null!;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                var surf = this.Surface;
                _labelTitle = new()
                {
                    Surface = this.Surface,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Centre = surf.XY(0.5f, 0.1f)
                };
                this.AddInstance(_labelTitle);
            }

            public override void Draw(IFrameEventArgs args)
            { 
            }

            public override void Update(IFrameEventArgs args)
            {
                if(GameStates.KeyInput.OnPress(Keys.R) && GameStates.KeyInput.Hold(Keys.LeftControl)) {
                    this.Extract().Foreach(s => { 
                        if (s != this) 
                            s.InstanceDestroy(args); 
                    });
                   // this.Initialize(this.SceneData);
                }
                _labelTitle.Text = SceneData.SyncInteractManager.TimeFlow ?
                    MenuLocalization.EscapeMenuTitleTimeFlow : MenuLocalization.EscapeMenuTitleTimePause;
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
