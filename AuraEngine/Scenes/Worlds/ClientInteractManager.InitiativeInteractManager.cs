using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class ClientInteractManager
    {
        private class InitiativeInteractManager(World world) : IInitiativeInteractManager
        {
            World _world = world;
        }
    }
}
