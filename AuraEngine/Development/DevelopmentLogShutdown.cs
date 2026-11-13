using System;

namespace AuraEngine.Development;

// Publish the exited state before potentially blocking log I/O, then publish
// again so any resulting logging failure can be observed when storage works.
internal static class DevelopmentLogShutdown
{
    internal static void WriteExitAndPublish(DevelopmentLog? log, string version, Action<object?> publish)
    {
        publish(log?.FileStorageFailure);
        log?.Write("information", "session.exited", version);
        publish(log?.FileStorageFailure);
    }

    internal static void DisposeAndPublishFailure(DevelopmentLog? log, Action<object> publish)
    {
        log?.Dispose();
        if (log?.FileStorageFailure is { } failure) publish(failure);
    }
}
