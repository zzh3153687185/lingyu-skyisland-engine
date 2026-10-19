using System;

namespace AuraEngine.Scenes;

internal sealed partial class LoadingScene
{
    // Expose a faulted initializer task without reflecting private fields or waiting on the render thread.
    internal Exception? LoadingFailure => _loadingTask.IsFaulted ? _loadingTask.Exception : null;
}
