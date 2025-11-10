using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;

namespace AuraEngine.Framework.Scenes
{
    public interface ICreateWorldSceneData : ISceneData
    {
        InputMethodManager IMM { get; }
    }
}