using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class SinglePlayerInteractManager
    {
        private class BlockTableInteracter : IIdTableInteracter
        {
            private readonly IdTables _idt;
            public BlockTableInteracter(World world)
            {
                this._idt = world.WorldTable;
            }

            public BlockTemplate? TryGetBlock(ushort id)
            {
                return _idt.TryGetBlock(id);
            }
        }
    }
}
