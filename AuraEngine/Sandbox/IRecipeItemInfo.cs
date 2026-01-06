using System.Collections.Generic;

namespace AuraEngine.Sandbox;

public interface IRecipeItemInfo
{
    IReadOnlyList<StaticItemRegistery> Materials { get; init; }
    IReadOnlyList<StaticItemRegistery> Results { get; init; }
}