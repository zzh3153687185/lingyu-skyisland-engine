using AuraEngine.Sandbox.Slots;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IContainerInteracter
    {
        T Access<T>(int inventoryId) where T : ItemContainer, new();
        Task<T> AccessAsync<T>(int inventoryId) where T : ItemContainer, new();
    }
}