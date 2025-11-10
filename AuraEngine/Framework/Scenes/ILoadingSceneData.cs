using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using static AuraEngine.Framework.Scenes.LoadingScene;

namespace AuraEngine.Framework.Scenes
{
    interface ILoadingSceneData : ISceneData { 
        int LoadPhase { get; }
        int LoadTotal { get; }
        new LoadingSurfaces SurfaceManager { get; }
        ILoadingProgressBar ProgressBar { get; }
        InputMethodManager IMM { get; init; }
    }
}
