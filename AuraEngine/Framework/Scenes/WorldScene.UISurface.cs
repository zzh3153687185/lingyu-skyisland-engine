using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{
    public class UISurface : Surface
    {
        public UISurface() : base()
        {
            this.Name = "UI";
        }
    }
}
