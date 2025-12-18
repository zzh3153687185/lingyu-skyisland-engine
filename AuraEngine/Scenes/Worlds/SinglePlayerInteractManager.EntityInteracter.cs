using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager 
    {
        private class EntityInteracter(World world) : GameObject<IWorldSceneData>, IEntityInteracter
        {
            private readonly World _world = world;

            public IWorldEntity<IPlayerEntityData> GetPlayer(PlayerIdentityToken token)
            {
                return _world.GeneratingBuffers.Entities.GetPlayer(token);
            }

            public override void Update(IFrameEventArgs args)
            {
                _world.GeneratingBuffers.Entities.UIUpdate(args);
            }
        }
    }
}
