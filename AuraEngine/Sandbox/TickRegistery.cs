using AuraEngine.Framework;
using System;
using System.Diagnostics;
using System.Threading;

namespace AuraEngine.Sandbox;

public class TickEventRegistery
{
    public TickEventRegistery(World world)
    {
        ThreadStart th = new(this.UpdateLoop);
        Thread thread = new(th)
        {
            IsBackground = true,
            Name = "World Tick Thread"
        };
        thread.Start();
        this._world = world;
    }

    private readonly World _world;
    private float _totalFrames = 0.0f;

    private class WorldEventArgs(TickEventRegistery reg) : IFrameEventArgs, IWorldEventArgs
    {
        private readonly TickEventRegistery _reg = reg;
        public float TimeElapsed { get; set; }
        public World World { get; init; } = reg._world;
        public float SceneTime => this._reg._totalFrames;
        public float RunBehindFrames => MathF.Max(0.0f, this._reg._runBehindMs / 16.0f);
    }

    private class EventEntry(TickEventRegistery reg)
    {
        public Action<IWorldEventArgs>? AllEvents;
        private float _lastTotalFrames;
        private readonly WorldEventArgs _args = new(reg);

        public void Update()
        {
            float curTime = reg._totalFrames;
            float elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            this._args.TimeElapsed = elapsed;
            this.AllEvents?.Invoke(this._args);
        }
    }

    public enum GameTickGroup
    {
        EveryTick = 0,
        EveryTwoTicksGroupA = 1,
        EveryTwoTicksGroupB = 2,
    }
    private float _runBehindMs = 0.0f;
    private readonly EventEntry[] _eventEntries = new EventEntry[3];

    public void Register(Action<IWorldEventArgs> action, GameTickGroup group)
    {
        this._eventEntries[(int)group].AllEvents += action;
    }
    public void Unregister(Action<IWorldEventArgs> action, GameTickGroup group)
    {
        this._eventEntries[(int)group].AllEvents -= action;
    }

    private void UpdateLoop()
    {
        bool flag = true;
        Stopwatch stopwatch = Stopwatch.StartNew();
        float nextUpdateMs = 0.0f;
        bool runBehind = false;

        while (!this._world.Disposed)
        {
            float tickDurationMs = 1000f / this._world.Settings.GameTicksPerSecond;
            nextUpdateMs += tickDurationMs;

            this._runBehindMs = stopwatch.ElapsedMilliseconds - nextUpdateMs;
            this._totalFrames = stopwatch.ElapsedMilliseconds / 16f;

            if (!runBehind || flag)
                this._eventEntries[0].Update();

            this._totalFrames = stopwatch.ElapsedMilliseconds / 16f;
            if (flag)
                this._eventEntries[1].Update();
            else
                this._eventEntries[2].Update();
            flag = !flag;

            float curMs = stopwatch.ElapsedMilliseconds;
            float sleepTimeMs = nextUpdateMs - curMs;
            if (sleepTimeMs > 0)
            {
                Thread.Sleep((int)sleepTimeMs);
            }
            else
            {
                // We're running behind; skip sleeping and next every frame update to catch up.
                runBehind = true;
            }
        }
    }
}
