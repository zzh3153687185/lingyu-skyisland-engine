using AuraEngine.Framework.Audio;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework.Scenes;

public interface IBackgroundMusicData
{
    public DynamicSong? BackgroundMusic { get; }
}
