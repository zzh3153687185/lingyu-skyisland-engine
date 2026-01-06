using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public interface IRecipeManager
{
    IReadOnlyCollection<IRecipeInfo> GetAllRecipes();
    IReadOnlyCollection<IRecipeInfo> GetRecipeByMaterial(string materialName);
    IReadOnlyCollection<IRecipeInfo> GetRecipeByResult(string resultName);
}
