using AuraEngine.Sandbox;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager 
    {
        private class ContainerInteracter(World world) : IContainerBuffer
        {
            WorldBuffer.ContainerBuffer _cbuf = world.DataBuffers.Container;

            T IContainerBuffer.Access<T>(int inventoryId)
            {
                return _cbuf.Access<T>(inventoryId);
            }

            Task<T> IContainerBuffer.AccessAsync<T>(int inventoryId)
            {
                return Task.Run(() => {
                    return _cbuf.Access<T>(inventoryId);
                });
            }
        }
    }
}
