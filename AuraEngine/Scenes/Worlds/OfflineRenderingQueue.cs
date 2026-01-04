using AuraEngine.Framework;
using AuraEngine.Sandbox;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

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
                OfflineRenderTask task = this._queue.Dequeue();
                task.Action.Invoke(args);
                ms = this._timer.ElapsedTicks * 1000f / Stopwatch.Frequency;
            }
            this._handleBoundMs = 2f;
            this._timer.Stop();
        }

        Dictionary<string, OfflineRenderTask> _existedTasks = []; 
        public void InsertTaskNoRepeat(OfflineRenderTask task, [CallerLineNumber] int lineNumber = 0, [CallerFilePath] string filePath = "")
        { 
            string identifier = filePath + ":" + lineNumber;
            if (this._existedTasks.ContainsKey(identifier)) return;
            this._existedTasks[identifier] = task;
            this.InsertTask(task);
        }
    }
}