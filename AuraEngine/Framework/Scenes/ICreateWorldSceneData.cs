using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;

namespace AuraEngine.Framework.Scenes
{
    public interface ICreateWorldSceneData : ISceneData, IImmData
    {
        CreateWorldScene.CreateWorldConfig CreateConfig { get; set; }
    }
}