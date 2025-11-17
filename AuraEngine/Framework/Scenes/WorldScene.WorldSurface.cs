using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;

namespace AuraEngine.Framework.Scenes;

public partial class WorldScene
{ 
    public class WorldSurface : Surface
    {
        public WorldSurface() : base()
        {
            this.Name = "World";
        }
    } 
}
