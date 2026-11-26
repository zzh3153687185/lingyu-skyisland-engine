namespace AuraEngine.DevStudio.Core;

/// <summary>Tracks a short status for the last failed workbench operation.</summary>
public sealed class OperationFailureStatus
{
    public string? ResourceKey { get; private set; }
    public bool HasFailure => ResourceKey is not null;

    public void Clear() => ResourceKey = null;

    public void Record(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        ResourceKey = error is CloudPreviewPreparationException
            ? "CloudPreviewNotSent"
            : "OperationFailed";
    }
}
