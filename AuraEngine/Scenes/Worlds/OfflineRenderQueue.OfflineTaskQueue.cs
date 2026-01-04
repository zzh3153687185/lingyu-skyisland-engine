using AuraEngine.Sandbox;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class OfflineRenderQueue
    {
        private class OfflineTaskQueue
        {
            // TO DO: We now use FIFO to manage offline render task.
            // A better algorithm should be implement. Such as using reaction ratio.
            private readonly Queue<OfflineRenderTask> _queue = [];
            public void Insert(OfflineRenderTask task)
            {
                this._queue.Enqueue(task);
            }
            public bool Empty => this._queue.Count == 0;

            public OfflineRenderTask Dequeue()
            {
                return this._queue.Dequeue();
            }
        }
    }
}