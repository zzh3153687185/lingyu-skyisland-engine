using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace AuraEngine.Utilities;

public static class ClipboardUtil
{
    #region SDL2 Clipboard Functions
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetClipboardText();

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int SDL_SetClipboardText(string text);

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern bool SDL_HasClipboardText();
    #endregion
     
    public static string GetText()
    {
        try
        {
            IntPtr ptr = SDL_GetClipboardText();
            if (ptr != IntPtr.Zero)
            {
                string? result = Marshal.PtrToStringUTF8(ptr);
                return result ?? string.Empty;
            }
            return string.Empty;
        }
        catch (Exception ex)
        { 
            return string.Empty;
        }
    }
     
    public static bool SetText(string text)
    {
        try
        {
            if (text == null) text = string.Empty;
            return SDL_SetClipboardText(text) == 0;
        }
        catch (Exception ex)
        { 
            return false;
        }
    }
     
    public static bool HasText()
    {
        try
        {
            return SDL_HasClipboardText();
        }
        catch (Exception ex)
        {
            return false;
        }
    }
}
