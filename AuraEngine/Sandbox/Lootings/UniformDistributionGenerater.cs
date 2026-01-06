using System.Collections.Generic;

namespace AuraEngine.Sandbox.Lootings;

public sealed class UniformDistributionGenerater(ItemTemplate template, int low, int high) : LootGenerater
{
    IDType _id = IDType.MaxValue;
    public override List<ItemRegistery> Generate(World world, IWorldEntity entity)
    {
        var table = world.WorldTables;
        if (_id == IDType.MaxValue)
        {
            _id = table.Register(template);
        }
        int x = GetRandom(world.GlobalData.LootingRNG, low, high);
        return [new ItemRegistery(_id, x, table.GetItem(_id).DefaultTag)];
    }
}