using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{
    public interface IShaderManager : IGameObject
    {
        Shader Create(Effect animInit);
    }
}
