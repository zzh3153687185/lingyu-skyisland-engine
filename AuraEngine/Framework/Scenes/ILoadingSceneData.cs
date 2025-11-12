using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using static AuraEngine.Framework.Scenes.LoadingScene;

namespace AuraEngine.Framework.Scenes
{
    public interface ILoadingSceneData : ISceneData
    {
        int LoadPhase { get; }
        int LoadTotal { get; } 
        ILoadingProgressBar ProgressBar { get; }
        InputMethodManager IMM { get; }
        DynamicSong? BackgroundMusic { get; }
    }
}
