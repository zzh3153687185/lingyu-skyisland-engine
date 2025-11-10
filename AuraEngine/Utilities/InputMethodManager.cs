using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Utilities;

using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;
using System.Runtime.InteropServices;

public class InputMethodManager
{
    #region Windows API
    [DllImport("imm32.dll")]
    private static extern IntPtr ImmGetContext(IntPtr hWnd);

    [DllImport("imm32.dll")]
    private static extern bool ImmSetOpenStatus(IntPtr himc, bool b);

    [DllImport("imm32.dll")]
    private static extern bool ImmGetOpenStatus(IntPtr himc);

    [DllImport("imm32.dll")]
    private static extern bool ImmSetCompositionWindow(IntPtr himc, ref COMPOSITIONFORM form);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    #endregion

    #region Structures
    private struct COMPOSITIONFORM
    {
        public int dwStyle;
        public vec2i ptCurrentPos;
        public Rectangle rcArea;
    }
    #endregion

    private static IntPtr _windowHandle;

    [GameInitializer]
    public static void Initialize()
    {
        _windowHandle = GameStates.Global.Window.Handle;
    }
     
    public static void OpenInputMethod()
    {
        if (_windowHandle == IntPtr.Zero) return;

        var himc = ImmGetContext(_windowHandle);
        if (himc != IntPtr.Zero)
        {
            ImmSetOpenStatus(himc, true);
        }
    }
     
    public static void CloseInputMethod()
    {
        if (_windowHandle == IntPtr.Zero) return;

        var himc = ImmGetContext(_windowHandle);
        if (himc != IntPtr.Zero)
        {
            ImmSetOpenStatus(himc, false);
        }
    }
     
    public static void MoveInputMethod(vec2i position)
    {
        if (_windowHandle == IntPtr.Zero) return;

        var himc = ImmGetContext(_windowHandle);
        if (himc == IntPtr.Zero) return;
         
        var screenPos = GetScreenPosition(position);

        var form = new COMPOSITIONFORM
        {
            dwStyle = 0, // CFS_vec2i
            ptCurrentPos = screenPos,
            rcArea = new Rectangle(0, 0, 0, 0)
        };

        ImmSetCompositionWindow(himc, ref form);
    }
     
    private static vec2i GetScreenPosition(vec2i relativePos)
    { 
        var windowBounds = GameStates.Global.Window.ClientBounds;
        return new vec2i(
            windowBounds.X + relativePos.X,
            windowBounds.Y + relativePos.Y
        );
    }

    public static bool IsInputMethodOpen()
    {
        if (_windowHandle == IntPtr.Zero) return false;

        var himc = ImmGetContext(_windowHandle);
        return himc != IntPtr.Zero && ImmGetOpenStatus(himc);
    }
}