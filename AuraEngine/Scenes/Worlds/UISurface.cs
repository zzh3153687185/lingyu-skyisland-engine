using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public class UISurface : Surface
    {
        public UISurface(string name) : base()
        {
            this.Name = name;
            this.RenderOrder = SpriteSortMode.FrontToBack;
        }
    }
}
