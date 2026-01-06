namespace AuraEngine.Sandbox;

public interface IIdTables
{ 
    BlockTemplate GetBlock(IDType id);
    ItemTemplate GetItem(IDType itemId);
    public IDType GetIdFor<T>(string namespaceIdentifier);
    ushort GetIdForItem(string itemNamespaceIdentifier);
    ushort TryGetIdForItem(string itemNamespaceIdentifier);
}