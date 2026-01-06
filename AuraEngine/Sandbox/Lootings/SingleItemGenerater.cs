using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox.Lootings;

public sealed class SingleItemGenerater(ItemTemplate template) : LootGenerater
{
    IDType _id = IDType.MaxValue;
    public override List<ItemRegistery> Generate(World world, IWorldEntity entity)
    {
        var table = world.WorldTables;
        if(_id == IDType.MaxValue)
        {
            _id = table.Register(template);
        }
        return [new ItemRegistery(_id, 1, table.GetItem(_id).DefaultTag)];
    }
}
