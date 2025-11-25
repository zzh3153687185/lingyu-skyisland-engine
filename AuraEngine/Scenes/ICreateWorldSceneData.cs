using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;

namespace AuraEngine.Scenes
{
    public interface ICreateWorldSceneData : ISceneData, IImmData
    {
        CreateWorldScene.CreateWorldConfig CreateConfig { get; set; }
    }
}