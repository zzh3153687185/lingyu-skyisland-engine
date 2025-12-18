using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IEntityInteracter
    {
        IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token);
    }
}