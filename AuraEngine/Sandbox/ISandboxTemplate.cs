namespace AuraEngine.Sandbox;

/// <summary>
/// All sandbox prefabs with a id. The id will be profiled by the world. <br/>
/// Ensure that all template has a empty parameter constructor so that when the world is loaded, the template can be created in id table.
/// </summary>
public interface ISandboxTemplate
{
    public IDType GetId(IdTables table);
    public string NamespaceIdentifier { get; }
}