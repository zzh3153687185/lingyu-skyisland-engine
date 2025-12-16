using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IIdTableInteracter
    {
        BlockTemplate? TryGetBlock(IDType id); 
    }
}