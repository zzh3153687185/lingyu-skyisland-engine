using System.Collections.Generic;

namespace AuraEngine.Sandbox.Recipes;

public sealed class DefaultExecuterFactory : IRecipeExecuterFactory
{
    private sealed class DefaultRecipeExecuter(IRecipeItemInfo recipe) : IRecipeExecuter
    {
        public IReadOnlyCollection<ItemRegistery> Execute(IIdTables table, IReadOnlyCollection<ItemRegistery> _)
        {
            ItemRegistery[] results = new ItemRegistery[recipe.Results.Count];
            for (int i = 0; i < recipe.Results.Count; i++)
            {
                IDType id = table.GetIdForItem(recipe.Results[i].ItemNamespaceIdentifier);
                results[i] = new ItemRegistery()
                {
                    ItemId = id,
                    Count = recipe.Results[i].Count,
                    Tag = recipe.Results[i].Tag
                };
            }
            return results;
        }
    }

    public IRecipeExecuter Create(IRecipeItemInfo info)
    {
        return new DefaultRecipeExecuter(info);
    }
}