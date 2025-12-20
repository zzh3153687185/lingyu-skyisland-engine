using AuraEngine.Sandbox;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager 
    {
        private class ContainerInteracter(World world) : IContainerInteracter
        {
            WorldBuffer.ContainerBuffer _cbuf = world.GeneratingBuffers.Container;

            T IContainerInteracter.Access<T>(int inventoryId)
            {
                return _cbuf.Access<T>(inventoryId);
            }

            Task<T> IContainerInteracter.AccessAsync<T>(int inventoryId)
            {
                return Task.Run(() => {
                    return _cbuf.Access<T>(inventoryId);
                });
            }
        }
    }
}
