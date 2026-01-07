using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IPlayerController : IWorldController
    {
        IWorldEntity<IPlayerEntityData> Entity { get; }
        PlayerInventoryView? InventoryView { get; }
        IWorldMouseHandler MouseHandler { get; }
        int HandSlotId { get; }
    }
}
