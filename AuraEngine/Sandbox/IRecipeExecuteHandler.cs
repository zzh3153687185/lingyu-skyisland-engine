using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public interface IRecipeExecuter
{
    public IReadOnlyCollection<ItemRegistery> Execute(IIdTables table, IReadOnlyCollection<ItemRegistery> materials);
}
