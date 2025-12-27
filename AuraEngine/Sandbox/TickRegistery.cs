using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AuraEngine.Sandbox;

public class TickEventRegistery
{
    public TickEventRegistery(World world)
    {
        this._oneFireEntry = new(this);
        for (int i = 0; i < 3; i++) this._eventEntries[i] = new(this);
        this._scheduledEntry = new(this);

        this._world = world;
    }

    public bool _started = false;

    public void Start()
    {
        if (this._started) throw new InvalidOperationException("You cannot start game tick multiple times.");
        this._started = true;

        ThreadStart th = new(this.UpdateLoop);
        Thread thread = new(th)
        {
            IsBackground = true,
            Name = "World Tick Thread"
        };
        thread.Start();
    }

    private readonly World _world;
    private volatile float _totalFrames = 0.0f;

    private class WorldEventArgs(TickEventRegistery reg) : IFrameEventArgs, IWorldEventArgs
    {
        private readonly TickEventRegistery _reg = reg;
        public float TimeElapsed { get; set; }
        public World World { get; init; } = reg._world;
        public float SceneTime => this._reg._totalFrames;
        public float RunBehindFrames => MathF.Max(0.0f, this._reg._runBehindMs / 16.0f);
    }
    private class ScheduledEventArgs(TickEventRegistery reg) : IGameEventArgs, IScheduledEventArgs
    {
        private readonly TickEventRegistery _reg = reg;

        public float SceneTime => this._reg._totalFrames;
    }
    private class OneFireEventEntry(TickEventRegistery reg)
    {
        private readonly List<Action<IWorldEventArgs>> _allEvents = new(4), _allEvents2 = new(2);
        private float _lastTotalFrames;
        private readonly WorldEventArgs _args = new(reg);

        private readonly object _lock1 = new(), _lock2 = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Add(e);
                Monitor.Exit(_lock1);
            }
            else
            {
                lock (this._lock2)
                {
                    this._allEvents2.Add(e);
                }
            }
        }
        public void Update()
        {
            float curTime = reg._totalFrames;
            float elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            this._args.TimeElapsed = elapsed;
            lock (this._lock1)
            {
                this._allEvents.Foreach(s => s.Invoke(this._args));
                this._allEvents.Clear();
            }
            lock (this._lock2)
            {
                this._allEvents2.Foreach(s => s.Invoke(this._args));
                this._allEvents2.Clear();
            }
        }
    }
    private class ScheduledEntry(TickEventRegistery reg)
    {
        private class ScheduledAction
        {
            public required Action<IScheduledEventArgs> Action { get; init; }
            public float CycleTimeFr { get; init; }
            public float Countdown { get; set; }
        }
        private readonly List<ScheduledAction> _allEvents = new(8), _pendingEvents = new(2);
        private float _lastTotalFrames;
        private readonly ScheduledEventArgs _args = new(reg);

        private readonly object _lock1 = new(), _lock2 = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(float timeFrame, Action<IScheduledEventArgs> action)
        {
            ScheduledAction cur = new() { Action = action, CycleTimeFr = timeFrame, Countdown = timeFrame };
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Add(cur);
                Monitor.Exit(_lock1);
            }
            else
            {
                lock (this._lock2)
                {
                    this._pendingEvents.Add(cur);
                }
            }
        }
        public void Update()
        {
            float curTime = reg._totalFrames;
            float elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            lock (this._lock1)
            {
                foreach (var elem in this._allEvents)
                {
                    elem.Countdown -= elapsed;
                    if (elem.Countdown <= 0)
                    {
                        elem.Countdown += elem.CycleTimeFr;
                        elem.Action.Invoke(this._args);
                    }
                }
                lock (this._lock2)
                {
                    this._allEvents.AddRange(this._pendingEvents);
                    this._pendingEvents.Clear();
                }
            }
        }
    }
    private class EventEntry(TickEventRegistery reg)
    {
        private readonly HashSet<Action<IWorldEventArgs>> _allEvents = new(8), _pendingAddEvents = new(2), _pendingRemoveEvents = new(2);
        private readonly object _lock1 = new(), _lock2 = new(), _lock3 = new();

        private float _lastTotalFrames;
        private readonly WorldEventArgs _args = new(reg);

        public void Update()
        {
            float curTime = reg._totalFrames;
            float elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            this._args.TimeElapsed = elapsed;
            lock (_lock1)
            {
                this._allEvents.Foreach(s => s.Invoke(this._args));
                lock (_lock2)
                {
                    foreach(var elem in _pendingAddEvents) _allEvents.Add(elem);
                    _pendingAddEvents.Clear();
                }
                lock (_lock3)
                {
                    foreach(var elem in _pendingRemoveEvents) _allEvents.Remove(elem);
                    _pendingRemoveEvents.Clear();
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(_lock1))
            {
                this._allEvents.Add(e);
                Monitor.Exit(_lock1);
            }
            else
            {
                lock (_lock2)
                {
                    this._pendingAddEvents.Add(e);
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Remove(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(_lock1))
            {
                this._allEvents.Remove(e);
                Monitor.Exit(_lock1);
            }
            else
            {
                lock (_lock3)
                {
                    this._pendingRemoveEvents.Add(e);
                }
            }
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
    private readonly OneFireEventEntry _oneFireEntry;
    private readonly ScheduledEntry _scheduledEntry;

    public void Register(Action<IWorldEventArgs> action, GameTickGroup group)
    {
        this._eventEntries[Unsafe.As<GameTickGroup, int>(ref group)].Add(action);
    }
    public void Unregister(Action<IWorldEventArgs> action, GameTickGroup group)
    {
        this._eventEntries[Unsafe.As<GameTickGroup, int>(ref group)].Remove(action);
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
            this._oneFireEntry.Update();

            if (!runBehind)
            {
                this._totalFrames = stopwatch.ElapsedMilliseconds / 16f;
                this._scheduledEntry.Update();
            }

            if (!runBehind || flag)
            {
                this._totalFrames = stopwatch.ElapsedMilliseconds / 16f;
                this._eventEntries[0].Update();
            }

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
                // We're running behind; skip sleeping and part of next frame update to catch up.
                runBehind = true;
            }
        }
    }

    public void RegisterOnce(Action<IWorldEventArgs> args)
    {
        this._oneFireEntry.Add(args);
    }

    public void RegisterScheduled(float timeFr, Action<IScheduledEventArgs> action)
    {
        this._scheduledEntry.Add(timeFr, action);
    }
}
