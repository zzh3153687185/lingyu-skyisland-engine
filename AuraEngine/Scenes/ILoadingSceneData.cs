using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities; 

namespace AuraEngine.Scenes
{
    public interface ILoadingSceneData : ISceneData, IBackgroundMusicData
    { 
        ILoadingProgressBar ProgressBar { get; }
        InputMethodManager IMM { get; }
        bool IsCompletedLoading { get; }
    }
}
