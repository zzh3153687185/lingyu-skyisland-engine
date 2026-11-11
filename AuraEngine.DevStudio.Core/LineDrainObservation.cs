namespace AuraEngine.DevStudio.Core;

/// <summary>Research wrapper for retaining both errors when coordinating separate drains.</summary>
public static class LineDrainObservation
{
    public enum State { Drained, Failed, Canceled }
    public sealed record Outcome(State Status, ResilientLineDrain.Result? Result, Exception? Error, Exception? SinkFailure);

    public static async Task<Outcome> ObserveAsync(Task<ResilientLineDrain.Result> drain)
    {
        ArgumentNullException.ThrowIfNull(drain);
        try
        {
            var result = await drain.ConfigureAwait(false);
            return new(State.Drained, result, null, result.SinkFailure);
        }
        catch (ResilientLineDrain.CanceledAfterSinkFailureException error)
        {
            return new(State.Canceled, null, error, error.SinkFailure);
        }
        catch (OperationCanceledException error)
        {
            return new(State.Canceled, null, error, null);
        }
        catch (ResilientLineDrain.ReadAfterSinkFailureException error)
        {
            return new(State.Failed, null, error, error.SinkFailure);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return new(State.Failed, null, error, null);
        }
    }
}
