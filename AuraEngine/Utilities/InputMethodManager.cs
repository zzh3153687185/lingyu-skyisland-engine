using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;

namespace AuraEngine.Utilities; 

public class InputMethodManager
{
    private static bool _immEnable = true;

    public InputMethodManager(bool immEnable)
    {
        if (immEnable) OpenInputMethod();
        else CloseInputMethod();
    }

    #region SDL2 IME Functions
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_StartTextInput();

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_StopTextInput();

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_SetTextInputRect(ref SDL_Rect rect);

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern bool SDL_IsTextInputActive();
    #endregion

    #region SDL Structures
    [StructLayout(LayoutKind.Sequential)]
    private struct SDL_Rect
    {
        public int x;
        public int y;
        public int w;
        public int h;
    }
    #endregion
     
    public void OpenInputMethod()
    {
        if (_immEnable) return;
        _immEnable = true;
        SDL_StartTextInput();
    }
     
    public void CloseInputMethod()
    {
        if (!_immEnable) return;
        _immEnable = false;
        SDL_StopTextInput();
    }
     
    public void MoveInputMethod(vec2i position, int width = 200, int height = 30)
    {
        var rect = new SDL_Rect
        {
            x = position.X,
            y = position.Y,
            w = width,
            h = height
        };

        SDL_SetTextInputRect(ref rect);
    }
     
    public bool IsInputMethodOpen()
    {
        return SDL_IsTextInputActive();
    }
}