using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Input;

public partial class KeyManager
{
    private KeyboardState _last, _cur;
    public KeyManager()
    {
        this._last = new KeyboardState();
        this._cur = this._last;
        GameStates.BeforeUpdate += this.Update;
    }

    private readonly bool[] _identityBufferCur = new bool[IdentitySettingsLib.IDENTITY_LENGTH],
        _identityBufferLast = new bool[IdentitySettingsLib.IDENTITY_LENGTH];
    private readonly float[] _charHoldTime = new float[256];
    private readonly float[] _charFlushTime = new float[256];

    public bool OnPress(KeyIdentity identity)
    {
        return this._identityBufferCur[(int)identity] && (!this._identityBufferLast[(int)identity]);
    }
    public bool Hold(KeyIdentity identity)
    {
        return this._identityBufferCur[(int)identity];
    }

    public bool OnPress(Keys keys)
    {
        return this._last.IsKeyUp(keys) && this._cur.IsKeyDown(keys);
    }
    public bool Hold(Keys keys)
    {
        return this._cur.IsKeyDown(keys);
    }
    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int vKey);

    private static KeyboardState QuickGenState()
    {
        // if window is not on focus, return empty state
        if (!GameStates.GameOnFocus)
            return new KeyboardState();

        List<Keys> keys = [];
        for (int i = 0; i < 256; i++)
        {
            if ((GetAsyncKeyState(i) & 0x8000) != 0)
                keys.Add((Keys)i);
        }
        return new KeyboardState([.. keys]);
    }

    internal void Update(Microsoft.Xna.Framework.GameTime timeElapsed)
    {
        this._last = this._cur;
        if (OperatingSystem.IsWindows())
            this._cur = QuickGenState();
        else
            this._cur = Keyboard.GetState();
        Array.Copy(this._identityBufferCur, this._identityBufferLast, IdentitySettingsLib.IDENTITY_LENGTH);

        float frameTime = (float)timeElapsed.ElapsedGameTime.TotalMilliseconds / 16.0f;

        for (int i = 0; i < 256; i++)
        {
            if (this.Hold((Keys)i)) this._charHoldTime[i] += frameTime;
            else this._charHoldTime[i] = 0;
            if (this._charHoldTime[i] >= 32.0f) this._charFlushTime[i] += frameTime;
        }

        for (int i = 0; i < IdentitySettingsLib.IDENTITY_LENGTH; i++)
        {
            KeyIdentity ki = (KeyIdentity)i;
            if (!IdentitySettingsLib.IsIdentityValid(ki)) continue;
            KeyIdentitySolution kiv = IdentitySettingsLib.GetIdentityValue(ki);
            this._identityBufferCur[i] = false;

            foreach (Keys k in kiv.Relatives)
            {
                if (this._cur.IsKeyDown(k))
                {
                    this._identityBufferCur[i] = true;
                    break;
                }
            }
        }
    }
}