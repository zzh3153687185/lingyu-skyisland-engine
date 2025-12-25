namespace AuraEngine.Sandbox;

public interface IIdTable
{
    BlockTemplate? TryGetBlock(IDType id);
    ItemTemplate? TryGetItem(IDType itemId);
}