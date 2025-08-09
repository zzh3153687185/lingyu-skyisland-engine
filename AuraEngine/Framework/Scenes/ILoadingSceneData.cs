using AuraEngine.Framework.Objects;

namespace AuraEngine.Framework.Scenes
{
    interface ILoadingSceneData : ISceneData { 
        int LoadPhase { get; }
        int LoadTotal { get; }
    }
}
