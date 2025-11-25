using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.Xna.Framework;
using AuraEngine.Framework; 

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{ 
    public class WorldSurface : Surface
    {
        IWorldSceneData _data;
        public WorldSurface(IWorldSceneData data) : base()
        {
            _data = data;
            this.Name = "World";
            this.Size = SurfaceSize.Auto;
        }
        public override void BeginDraw(IFrameEventArgs args)
        {
            this.RenderOrder = Microsoft.Xna.Framework.Graphics.SpriteSortMode.FrontToBack;
            this.Transform = _data.Camera.ViewTransform * Matrix.CreateTranslation(this.Size.Width * 0.5f, this.Size.Height * 0.5f, 0.0f);
            base.BeginDraw(args);
        }
    } 
}
