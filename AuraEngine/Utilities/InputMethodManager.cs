using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Utilities; 

public class InputMethodManager
{
    private static bool _immEnable = true;

    public InputMethodManager(bool immEnable)
    {
        if (immEnable) OpenInputMethod();
        else CloseInputMethod();
    }

    [GameInitializer(1)]
    public static void Initialize()
    {
        GameStates.Global.Window.TextInput += IMM_TextInput;
        GameStates.AfterUpdate += (time) =>
        {
            _inputBuffer.Clear();
            if (GameStates.KeyInput.Hold(Keys.LeftControl) && GameStates.KeyInput.OnPress(Keys.V))
            {
                if (ClipboardUtil.HasText())
                {
                    string clipText = ClipboardUtil.GetText();
                    foreach (char c in clipText)
                    {
                        IMM_TextInput(null, new(c));
                    }
                }
            }
        };
    }

    private static List<char> _inputBuffer = new(4);

    public static InputMethodManager Instance { get; private set; } = new(false);

    private static void IMM_TextInput(object? sender, TextInputEventArgs args)
    {
        if (!_immEnable) return;
        if (args.Character < 32 && args.Character != '\b') return;
        _inputBuffer.Add(args.Character);
    }

    /// <summary>
    /// Reads and returns the current contents of the input buffer as a string.
    /// </summary>
    /// <remarks>After calling this method, the input buffer is cleared. This method is not thread-safe;
    /// concurrent calls may result in undefined behavior.</remarks>
    /// <returns>A string containing all characters currently in the input buffer. Returns an empty string if the buffer is
    /// empty.</returns>
    public string Read()
    {
        int count = _inputBuffer.Count;
        if (count == 0) return string.Empty;
        string ret;
        if (count == 1) ret = _inputBuffer[0].ToString();
        else
        {
            var chars = _inputBuffer.ToArray();
            ret = new string(chars);
        }
        _inputBuffer.Clear();
        return ret;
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
        _immEnable = false;
        // SDL may re-enable text input while a window is recreated or gains focus.
        // The managed flag alone is not authoritative for the native IME state.
        if (SDL_IsTextInputActive()) SDL_StopTextInput();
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
