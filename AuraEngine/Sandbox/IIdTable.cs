namespace AuraEngine.Sandbox;

public interface IIdTable
{ 
    BlockTemplate GetBlock(IDType id);
    ItemTemplate GetItem(IDType itemId);
    public IDType GetIdFor<T>(string namespaceIdentifier);
}