using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        private class MainMenuPage : EscapePage
        {
            public override void Draw(IFrameEventArgs args)
            { 
            }

            public override void Update(IFrameEventArgs args)
            { 
            } 

            public override void Activate(IEscapePageActivateArgs args)
            {
                base.Activate(args);
            }
        }
    }
}
