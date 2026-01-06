using System.Collections.Generic;

namespace AuraEngine.Sandbox.Lootings;

public sealed class ProbableItemGenerater(ItemTemplate template, float probablity) : LootGenerater
{
    private IDType _id = IDType.MaxValue;
    public override List<ItemRegistery> Generate(World world, IWorldEntity entity)
    {
        var table = world.WorldTables;
        if (this._id == IDType.MaxValue)
        {
            this._id = table.Register(template);
        }
        float x = GetRandom(world.GlobalData.LootingRNG, 0.0f, 1.0f);
        if (x < probablity)
            return [new ItemRegistery(this._id, 1, table.GetItem(this._id).DefaultTag)];
        else
            return [];
    }
}
