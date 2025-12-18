using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class InitiativeInteractManager(World world) : IInitiativeInteractManager
        {
            World _world = world;

            public void SaveWorld()
            {
                _world.Files.SaveAll();
            }
        }
    }
}
