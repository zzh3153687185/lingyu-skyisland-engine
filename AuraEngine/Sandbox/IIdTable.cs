namespace AuraEngine.Sandbox;

public interface IIdTable
{
    BlockTemplate? TryGetBlock(IDType id);
    BlockTemplate GetBlock(IDType id);
    ItemTemplate? TryGetItem(IDType itemId);
}