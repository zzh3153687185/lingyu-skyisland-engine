using AuraEngine.Framework;
using System;
using System.Diagnostics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class OfflineRenderQueue : IOfflineRenderQueue
    {
        private readonly Stopwatch _timer = new();
        private float _handleBoundMs = 2.0f;

        public void StartFrame()
        {
            this._timer.Restart();
        }
        private readonly OfflineTaskQueue _queue = new();

        public void InsertTask(OfflineRenderTask task)
        {
            this._queue.Insert(task);
        }

        public void LeaveFrame(IFrameEventArgs args)
        {
            float ms = this._timer.ElapsedTicks * 1000f / Stopwatch.Frequency;
            if (ms >= this._handleBoundMs)
            {
                this._handleBoundMs *= MathF.Pow(1.5f, args.TimeElapsed);
            }
            if (ms >= this._handleBoundMs) return;

            while (ms < this._handleBoundMs)
            {
                if (this._queue.Empty) break;
                OfflineRenderTask task = this._queue.Peek();
                task.Action.Invoke(args);
                ms = this._timer.ElapsedTicks * 1000f / Stopwatch.Frequency;
            }
            this._handleBoundMs = 2f;
            this._timer.Stop();
        }
    }
}