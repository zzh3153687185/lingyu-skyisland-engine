using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace AuraEngine.Framework.Input;

public partial class KeyManager
{
    private readonly object _eventLock = new();
    private readonly bool[] _pendingPresses = new bool[256], _pressed = new bool[256],
        _eventDown = new bool[256], _blockedUntilRelease = new bool[256];
    private readonly bool[] _identityBufferCur = new bool[IdentitySettingsLib.IDENTITY_LENGTH],
        _identityPressed = new bool[IdentitySettingsLib.IDENTITY_LENGTH];
    private readonly float[] _charHoldTime = new float[256], _charFlushTime = new float[256];
    private KeyboardState _cur;
    private bool _acceptEvents = true;
    private Game? _sourceGame;
    private readonly bool _trace = Environment.GetEnvironmentVariable("AURA_INPUT_TRACE") == "1";
    private readonly Queue<string> _recentEdges = new();
    private long _frameCount, _keyDownCount, _keyUpCount, _attachCount, _focusChangeCount, _focusResetCount;
    private long _lastEdgeFrame, _lastFrameTicks = -1, _repeatedFrameTimeCount;
    private string? _lastKey, _lastEvent;
    private DateTimeOffset? _lastEventUtc;

    public sealed record InputDiagnostics(bool Attached, bool Active, bool AcceptEvents,
        long FrameCount, long KeyDownCount, long KeyUpCount, long AttachCount, long FocusChangeCount, long FocusResetCount,
        string? LastKey, string? LastEvent, DateTimeOffset? LastEventUtc, long LastEdgeFrame,
        string[] RecentEdges, string[] CurrentPressed, string[] HeldKeys, long RepeatedFrameTimeCount);

    /// <summary>Bounded copies of physical key diagnostics; no typed text or mutable input state is exposed.</summary>
    public InputDiagnostics CaptureDiagnostics()
    {
        lock (_eventLock)
        {
            List<string> pressed = [];
            for (int i = 0; i < _pressed.Length; i++) if (_pressed[i]) pressed.Add(((Keys)i).ToString());
            return new(_sourceGame is not null, _sourceGame?.IsActive ?? _acceptEvents, _acceptEvents,
                _frameCount, _keyDownCount, _keyUpCount, _attachCount, _focusChangeCount, _focusResetCount,
                _lastKey, _lastEvent, _lastEventUtc, _lastEdgeFrame, _recentEdges.ToArray(),
                [.. pressed], Array.ConvertAll(_cur.GetPressedKeys(), key => key.ToString()), _repeatedFrameTimeCount);
        }
    }

    private void TraceInput(string message)
    {
        if (_trace) Console.WriteLine($"[AuraInput] {DateTimeOffset.UtcNow:o} {message}");
    }

    public KeyManager() : this(true) { }

    // Tests drive the same event/frame methods without subscribing to static engine events.
    internal KeyManager(bool subscribeToGameLoop)
    {
        if (subscribeToGameLoop) GameStates.BeforeUpdate += Update;
    }

    internal void Attach(Game game)
    {
        Detach();
        _sourceGame = game;
        _attachCount++;
        SetFocus(game.IsActive, Keyboard.GetState());
        game.Window.KeyDown += OnKeyDown;
        game.Window.KeyUp += OnKeyUp;
        game.Activated += OnActivated;
        game.Deactivated += OnDeactivated;
        game.Exiting += OnExiting;
        TraceInput($"attach count={_attachCount} active={game.IsActive}");
    }

    private void Detach()
    {
        if (_sourceGame is not null)
        {
            _sourceGame.Window.KeyDown -= OnKeyDown;
            _sourceGame.Window.KeyUp -= OnKeyUp;
            _sourceGame.Activated -= OnActivated;
            _sourceGame.Deactivated -= OnDeactivated;
            _sourceGame.Exiting -= OnExiting;
            _sourceGame = null;
        }
        SetFocus(false);
    }

    private void OnKeyDown(object? sender, InputKeyEventArgs args) => RecordKeyDown(args.Key);
    private void OnKeyUp(object? sender, InputKeyEventArgs args) => RecordKeyUp(args.Key);
    private void OnActivated(object? sender, EventArgs args)
    {
        TraceInput($"activated event frame={_frameCount}");
        SetFocus(true, Keyboard.GetState());
    }
    private void OnDeactivated(object? sender, EventArgs args)
    {
        TraceInput($"deactivated event frame={_frameCount}");
        SetFocus(false);
    }
    private void OnExiting(object? sender, EventArgs args) => Detach();

    internal void RecordKeyDown(Keys key)
    {
        int index = (int)key;
        if ((uint)index >= 256) return;
        lock (_eventLock)
        {
            _keyDownCount++;
            _lastKey = key.ToString(); _lastEvent = "down"; _lastEventUtc = DateTimeOffset.UtcNow;
            TraceInput($"down key={key} count={_keyDownCount} frame={_frameCount} focus={_acceptEvents} repeat={_eventDown[index]} blocked={_blockedUntilRelease[index]}");
            if (!_acceptEvents || _eventDown[index]) return;
            _eventDown[index] = true;
            if (!_blockedUntilRelease[index]) _pendingPresses[index] = true;
        }
    }

    internal void RecordKeyUp(Keys key)
    {
        int index = (int)key;
        if ((uint)index >= 256) return;
        lock (_eventLock)
        {
            _keyUpCount++;
            _lastKey = key.ToString(); _lastEvent = "up"; _lastEventUtc = DateTimeOffset.UtcNow;
            TraceInput($"up key={key} count={_keyUpCount} frame={_frameCount} focus={_acceptEvents}");
            _eventDown[index] = false;
            _blockedUntilRelease[index] = false;
        }
    }

    internal void SetFocus(bool focused, KeyboardState baseline = default)
    {
        lock (_eventLock)
        {
            _focusResetCount++;
            if (_acceptEvents != focused)
            {
                _focusChangeCount++;
                TraceInput($"focus active={focused} frame={_frameCount}");
            }
            _acceptEvents = focused;
            _cur = focused ? baseline : default;
            Array.Clear(_pendingPresses);
            Array.Clear(_pressed);
            Array.Clear(_eventDown);
            Array.Clear(_blockedUntilRelease);
            Array.Clear(_identityBufferCur);
            Array.Clear(_identityPressed);
            Array.Clear(_charHoldTime);
            Array.Clear(_charFlushTime);
            // Switching back to the game must not interpret the activation key as an action.
            if (focused)
                foreach (Keys key in baseline.GetPressedKeys())
                    if ((uint)(int)key < 256)
                        _eventDown[(int)key] = _blockedUntilRelease[(int)key] = true;
        }
    }

    public bool OnPress(KeyIdentity identity) => _identityPressed[(int)identity];
    public bool Hold(KeyIdentity identity) => _identityBufferCur[(int)identity];
    public bool OnPress(Keys key) => (uint)(int)key < 256 && _pressed[(int)key];
    public bool Hold(Keys key) => _acceptEvents && _cur.IsKeyDown(key);

    internal void Update(GameTime timeElapsed) => AdvanceFrame(Keyboard.GetState(), GameStates.GameOnFocus, timeElapsed);

    internal void AdvanceFrame(KeyboardState snapshot, bool focused, GameTime timeElapsed)
    {
        lock (_eventLock)
        {
            _frameCount++;
            long ticks = timeElapsed.TotalGameTime.Ticks;
            if (ticks == _lastFrameTicks) _repeatedFrameTimeCount++;
            _lastFrameTicks = ticks;
            if (!focused) { SetFocus(false); return; }
            // Also recover safely if a platform did not deliver its activation event.
            if (!_acceptEvents) SetFocus(true, snapshot);
            KeyboardState last = _cur;
            _cur = snapshot;
            float frameTime = (float)timeElapsed.ElapsedGameTime.TotalMilliseconds / 16.0f;
            for (int i = 0; i < 256; i++)
            {
                Keys key = (Keys)i;
                bool held = _cur.IsKeyDown(key);
                if (!held && !_eventDown[i]) _blockedUntilRelease[i] = false;
                // The event latch survives a complete down/up between two frame snapshots.
                // Snapshot edges remain a fallback for platforms without window key events.
                _pressed[i] = !_blockedUntilRelease[i] && (_pendingPresses[i] || (last.IsKeyUp(key) && held));
                if (_pressed[i])
                {
                    _lastEdgeFrame = _frameCount;
                    if (_recentEdges.Count == 8) _recentEdges.Dequeue();
                    _recentEdges.Enqueue($"{_frameCount}:{key}");
                    TraceInput($"edge key={key} frame={_frameCount} held={held}");
                }
                _pendingPresses[i] = false;
                if (held) _charHoldTime[i] += frameTime;
                else { _charHoldTime[i] = 0; _charFlushTime[i] = 0; }
                if (_charHoldTime[i] >= 32.0f) _charFlushTime[i] += frameTime;
            }
            for (int i = 0; i < IdentitySettingsLib.IDENTITY_LENGTH; i++)
            {
                bool wasHeld = _identityBufferCur[i];
                _identityBufferCur[i] = _identityPressed[i] = false;
                KeyIdentity identity = (KeyIdentity)i;
                if (!IdentitySettingsLib.IsIdentityValid(identity)) continue;
                bool anyPress = false;
                foreach (Keys key in IdentitySettingsLib.GetIdentityValue(identity).Relatives)
                {
                    _identityBufferCur[i] |= Hold(key);
                    anyPress |= OnPress(key);
                }
                // Keep the existing aggregate semantics: another bound key while this
                // identity is already held is not a second identity press.
                _identityPressed[i] = !wasHeld && anyPress;
            }
        }
    }
}
