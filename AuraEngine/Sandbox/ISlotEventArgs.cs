namespace AuraEngine.Sandbox;

public interface ISlotEventArgs
{
    ItemRegistery OldRegistery { get; }
    ItemRegistery NewRegistery { get; }
}
