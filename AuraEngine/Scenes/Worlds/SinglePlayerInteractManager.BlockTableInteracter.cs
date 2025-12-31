using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class WorldTableInteracter : IIdTable
        {
            private readonly IdTables _idt;
            public WorldTableInteracter(World world)
            {
                this._idt = world.WorldTables;
            }

            public BlockTemplate? TryGetBlock(IDType id)
            {
                return _idt.TryGetBlock(id);
            }

            public BlockTemplate GetBlock(IDType id)
            {
                return _idt.GetBlock(id);
            }

            public ItemTemplate? TryGetItem(IDType id)
            {
                return _idt.TryGetItem(id);
            }
        }
    }
}
