using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class WorldTableInteracter : IIdTables
        {
            private readonly IdTables _idt;
            public WorldTableInteracter(World world)
            {
                this._idt = world.WorldTables;
            } 

            public BlockTemplate GetBlock(IDType id)
            {
                return _idt.GetBlock(id);
            }

            public ushort GetIdFor<T>(string namespaceIdentifier)
            {
                return _idt.GetIdFor<T>(namespaceIdentifier);
            }

            public ushort GetIdForItem(string itemNamespaceIdentifier)
            {
                return this._idt.GetIdForItem(itemNamespaceIdentifier);
            }

            public ItemTemplate GetItem(IDType id)
            {
                return _idt.GetItem(id);
            }

            public ushort TryGetIdForItem(string itemNamespaceIdentifier)
            {
                return this._idt.TryGetIdForItem(itemNamespaceIdentifier);
            }
        }
    }
}
