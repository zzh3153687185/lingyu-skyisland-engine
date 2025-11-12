using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Objects
{
    public interface IScene
    {
        ISceneData Data { get; }
        RenderTarget2D Draw(GameTime args);
        void Update(GameTime args);
        void Leave();
    }
}
