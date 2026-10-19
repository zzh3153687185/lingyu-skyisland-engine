using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;

[assembly: InternalsVisibleTo("AuraEngine.Test")]

namespace AuraEngine.Sandbox;

public class TickEventRegistery
{
    public TickEventRegistery(World world)
        : this(world, () => world.Settings.GameTicksPerSecond, () => world.Disposed)
    {
    }

    // Exercise the actual loop in headless tests, without graphics or world files.
    internal TickEventRegistery(Func<float> ticksPerSecond, Func<bool>? isDisposed = null)
        : this(null, ticksPerSecond, isDisposed ?? (() => false))
    {
    }

    private TickEventRegistery(World? world, Func<float> ticksPerSecond, Func<bool> isDisposed)
    {
        this._oneFireEntry = new(this);
        for (int i = 0; i < 3; i++) this._eventEntries[i] = new(this);
        this._scheduledEntry = new(this);

        this._world = world!;
        this._ticksPerSecond = ticksPerSecond;
        this._isDisposed = isDisposed;
    }

    private readonly object _lifecycleLock = new();
    private readonly ManualResetEventSlim _stopRequested = new(false);
    private readonly Func<float> _ticksPerSecond;
    private readonly Func<bool> _isDisposed;
    private Thread? _thread;
    private volatile Exception? _failure;
    public Exception? Failure => this._failure;
    public bool IsCurrentThread => Thread.CurrentThread == this._thread;
    public bool _started = false;

    public void Start()
    {
        lock (this._lifecycleLock)
        {
            if (this._started || this._stopRequested.IsSet)
                throw new InvalidOperationException("You cannot start a stopped or already started world tick loop.");
            this._started = true;
            this._thread = new Thread(this.RunLoop)
            {
                IsBackground = true,
                Name = "World Tick Thread"
            };
            this._thread.Start();
        }
    }

    /// <summary>
    /// Returns true only after all callbacks finish. On timeout or a self-join attempt,
    /// the caller must not save or release world state yet.
    /// </summary>
    public bool Stop(TimeSpan timeout)
    {
        if (timeout < TimeSpan.Zero || timeout.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeout));
        Thread? thread;
        lock (this._lifecycleLock)
        {
            this._stopRequested.Set();
            thread = this._thread;
        }
        if (thread is null) return true;
        if (Thread.CurrentThread == thread) return false;
        return thread.Join(timeout);
    }

    private void RunLoop()
    {
        try
        {
            this.UpdateLoop();
        }
        catch (Exception exception)
        {
            this._failure = exception;
            this._stopRequested.Set();
            Trace.TraceError($"World tick loop stopped: {exception}");
        }
    }

    private readonly World _world;
    private double _totalFrames = 0.0f;

    private class WorldEventArgs(TickEventRegistery reg) : IFrameEventArgs, IWorldEventArgs
    {
        private readonly TickEventRegistery _reg = reg;
        public float TimeElapsed { get; set; }
        public World World { get; init; } = reg._world;
        public float SceneTime => (float)this._reg._totalFrames;
        public float RunBehindFrames => MathF.Max(0.0f, (float)(this._reg._runBehindMs / 16.0));
    }
    private class ScheduledEventArgs(TickEventRegistery reg) : IGameEventArgs, IScheduledEventArgs
    {
        private readonly TickEventRegistery _reg = reg;

        public float SceneTime => (float)this._reg._totalFrames;
    }
    private class OneFireEventEntry(TickEventRegistery reg)
    {
        private readonly List<Action<IWorldEventArgs>> _allEvents = new(4), _allEvents2 = new(2);
        private double _lastTotalFrames;
        private readonly WorldEventArgs _args = new(reg);

        private readonly object _lock1 = new(), _lock2 = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Add(e);
                Monitor.Exit(this._lock1);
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
            double curTime = reg._totalFrames;
            double elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            this._args.TimeElapsed = (float)elapsed;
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
            public double Countdown { get; set; }
        }
        private readonly List<ScheduledAction> _allEvents = new(8), _pendingEvents = new(2);
        private double _lastTotalFrames;
        private readonly ScheduledEventArgs _args = new(reg);

        private readonly object _lock1 = new(), _lock2 = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(float timeFrame, Action<IScheduledEventArgs> action)
        {
            ScheduledAction cur = new() { Action = action, CycleTimeFr = timeFrame, Countdown = timeFrame };
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Add(cur);
                Monitor.Exit(this._lock1);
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
            double curTime = reg._totalFrames;
            double elapsed = curTime - this._lastTotalFrames;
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

        private double _lastTotalFrames;
        private readonly WorldEventArgs _args = new(reg);

        public void Update()
        {
            double curTime = reg._totalFrames;
            double elapsed = curTime - this._lastTotalFrames;
            this._lastTotalFrames = curTime;
            this._args.TimeElapsed = (float)elapsed;
            lock (this._lock1)
            {
                this._allEvents.Foreach(s => s.Invoke(this._args));
                lock (this._lock2)
                {
                    foreach (var elem in this._pendingAddEvents) this._allEvents.Add(elem);
                    this._pendingAddEvents.Clear();
                }
                lock (this._lock3)
                {
                    foreach (var elem in this._pendingRemoveEvents) this._allEvents.Remove(elem);
                    this._pendingRemoveEvents.Clear();
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Add(e);
                Monitor.Exit(this._lock1);
            }
            else
            {
                lock (this._lock2)
                {
                    this._pendingAddEvents.Add(e);
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Remove(Action<IWorldEventArgs> e)
        {
            if (Monitor.TryEnter(this._lock1))
            {
                this._allEvents.Remove(e);
                Monitor.Exit(this._lock1);
            }
            else
            {
                lock (this._lock3)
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
    private double _runBehindMs = 0.0f;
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
        double nextUpdateMs = 0.0f;
        bool runBehind = false;

        while (!this._stopRequested.IsSet && !this._isDisposed())
        {
            float ticksPerSecond = this._ticksPerSecond();
            if (!float.IsFinite(ticksPerSecond) || ticksPerSecond <= 0f)
                throw new InvalidOperationException("World tick rate must be finite and greater than zero.");
            double tickDurationMs = 1000.0 / ticksPerSecond;
            nextUpdateMs += tickDurationMs;

            this._runBehindMs = stopwatch.ElapsedTicks * 1000.0 / Stopwatch.Frequency - nextUpdateMs;

            this._totalFrames = this.CalculateFrames(stopwatch);
            this._oneFireEntry.Update();

            if (!runBehind)
            {
                this._totalFrames = this.CalculateFrames(stopwatch);
                this._scheduledEntry.Update();
            }

            if (!runBehind || flag)
            {
                this._totalFrames = this.CalculateFrames(stopwatch);
                this._eventEntries[0].Update();
            }

            this._totalFrames = this.CalculateFrames(stopwatch);
            if (flag)
                this._eventEntries[1].Update();
            else
                this._eventEntries[2].Update();
            flag = !flag;

            double curMs = stopwatch.ElapsedTicks * 1000.0 / Stopwatch.Frequency;
            double sleepTimeMs = nextUpdateMs - curMs;
            if (sleepTimeMs >= 0.5f)
            {
                this._stopRequested.Wait(TimeSpan.FromMilliseconds(sleepTimeMs));
                runBehind = false;
            }
            else if (sleepTimeMs <= 0.0f)
            {
                // We're running behind; skip sleeping and part of next frame update to catch up.
                runBehind = true;
            }
            else
            {
                sleepTimeMs = nextUpdateMs - stopwatch.Elapsed.TotalMilliseconds;
                if (sleepTimeMs > 0.0)
                    this._stopRequested.Wait(TimeSpan.FromMilliseconds(sleepTimeMs));
            }
        }
    }

    internal static double FramesFromElapsedTicks(long elapsedTicks, long frequency)
    {
        if (frequency <= 0) throw new ArgumentOutOfRangeException(nameof(frequency));
        return elapsedTicks * (1000.0 / frequency) / 16.0;
    }

    private double CalculateFrames(Stopwatch stopwatch)
    {
        return FramesFromElapsedTicks(stopwatch.ElapsedTicks, Stopwatch.Frequency);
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
