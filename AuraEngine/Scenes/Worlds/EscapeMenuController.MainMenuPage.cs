using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using System.Reflection.Emit;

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
                _labelTitle = new()
                {
                    Surface = this.Surface,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Text = SceneData.SyncInteractManager.TimeFlow ? 
                        MenuLocalization.EscapeMenuTitleTimeFlow : MenuLocalization.EscapeMenuTitleTimePause

                };
            }

            public override void Draw(IFrameEventArgs args)
            { 
            }

            public override void Update(IFrameEventArgs args)
            { 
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
