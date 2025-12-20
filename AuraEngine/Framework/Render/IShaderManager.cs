using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.Framework.Render
{ 
    public interface IShaderManager : IGameObject
    {
        MGShader Create(Effect animInit);
        T Create<T>() where T : IShader, IGameObject, new();
    }
}
