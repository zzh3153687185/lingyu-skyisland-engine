using AuraEngine.Framework.Render;

namespace AuraEngine.Scenes.Worlds;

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
