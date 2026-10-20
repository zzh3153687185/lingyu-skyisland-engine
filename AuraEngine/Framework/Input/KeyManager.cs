using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;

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
        SetFocus(game.IsActive, Keyboard.GetState());
        game.Window.KeyDown += OnKeyDown;
        game.Window.KeyUp += OnKeyUp;
        game.Activated += OnActivated;
        game.Deactivated += OnDeactivated;
        game.Exiting += OnExiting;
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
    private void OnActivated(object? sender, EventArgs args) => SetFocus(true, Keyboard.GetState());
    private void OnDeactivated(object? sender, EventArgs args) => SetFocus(false);
    private void OnExiting(object? sender, EventArgs args) => Detach();

    internal void RecordKeyDown(Keys key)
    {
        int index = (int)key;
        if ((uint)index >= 256) return;
        lock (_eventLock)
        {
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
            _eventDown[index] = false;
            _blockedUntilRelease[index] = false;
        }
    }

    internal void SetFocus(bool focused, KeyboardState baseline = default)
    {
        lock (_eventLock)
        {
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
