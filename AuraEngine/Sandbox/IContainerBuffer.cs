using AuraEngine.Sandbox.Slots;
using System.Threading.Tasks;

namespace AuraEngine.Sandbox;

public interface IContainerBuffer
{
    T Access<T>(int inventoryId) where T : ItemContainer;
    Task<T> AccessAsync<T>(int inventoryId) where T : ItemContainer;
}