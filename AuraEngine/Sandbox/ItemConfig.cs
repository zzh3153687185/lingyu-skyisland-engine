namespace AuraEngine.Sandbox;

public readonly struct ItemConfig
{
    public ItemState State { get; init; }
    public bool HasDeleteAction { get; init; } 
}