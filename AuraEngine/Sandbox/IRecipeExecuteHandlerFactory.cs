namespace AuraEngine.Sandbox;

public interface IRecipeExecuterFactory
{
    public IRecipeExecuter Create(IRecipeItemInfo info);
}