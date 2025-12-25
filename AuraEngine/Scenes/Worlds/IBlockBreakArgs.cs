using AuraEngine.Framework; 

namespace AuraEngine.Scenes.Worlds;

public interface IBlockBreakArgs : IGameEventArgs
{
    IDType OldBlockId { get; set; } 
    vec2i WorldCoord {  get; set; }
}