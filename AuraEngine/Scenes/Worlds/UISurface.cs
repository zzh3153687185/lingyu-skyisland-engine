using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class UISurface : Surface
    {
        public UISurface() : base()
        {
            this.Name = "UI";
            this.RenderOrder = SpriteSortMode.FrontToBack;
        }
    }
}
