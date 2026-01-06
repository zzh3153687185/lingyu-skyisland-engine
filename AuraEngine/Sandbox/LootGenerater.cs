using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public abstract class LootGenerater
{
    public abstract List<ItemRegistery> Generate(World world, IWorldEntity entity);
}
