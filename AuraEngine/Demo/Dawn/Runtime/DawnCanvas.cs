using AuraEngine.Framework;
using AuraEngine.Development;
using AuraEngine.Framework.Input;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Resources;

namespace AuraEngine.Demo.Dawn.Runtime;

public static class DawnText
{
    private static readonly ResourceManager Resources = new("AuraEngine.Demo.Dawn.Runtime.DawnStrings", typeof(DawnText).Assembly);
    public static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
    public static string Format(string key, params object[] values) => string.Format(CultureInfo.CurrentUICulture, Get(key), values);
}

/// <summary>Pixel-aligned, resolution-independent UI with one click owner per frame.</summary>
internal sealed class DawnCanvas
{
    private readonly List<(rect Area, Action Action)> _buttons = new();
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.Ordinal);
    private readonly DawnItemIcons _itemIcons = new();
    private Texture2D? _pixel;
    private (float X,float Y)? _lastHover, _frameHover;
    private long _hoverStart;
    public float Scale { get; private set; } = 1;
    public vec2 Offset { get; private set; }
    public bool ReduceMotion { get; set; }
    public static readonly col Ink = new(224,231,213), Muted = new(151,172,160), Jade = new(94,190,170), Amber = new(233,181,91);
    public void Begin()
    {
        var size = GameStates.Global.Window.Size;
        Scale = MathF.Min(size.X/1280f, size.Y/720f);
        Offset = (size - new vec2(1280,720)*Scale)*.5f;
        _lastHover=_frameHover;
        _frameHover=null;
        _buttons.Clear();
    }
    public void ClearInput() => _buttons.Clear();
    public void HitArea(float x,float y,float width,float height,Action action)
        => _buttons.Add((new rect(x,y,width,height),action));
    public bool IsPointerOverControl()
    {
        vec2 point=(MouseSystem.RawPosition-Offset)/Scale;
        return _buttons.Exists(button=>button.Area.Contains(point));
    }
    public bool DispatchClick()
    {
        if (!MouseSystem.IsLeftClick()) return false;
        vec2 mouse = (MouseSystem.RawPosition-Offset)/Scale;
        for(int i=_buttons.Count-1;i>=0;i--)
            if(_buttons[i].Area.Contains(mouse)) { _buttons[i].Action(); return true; }
        return false;
    }
    public Texture2D Texture(string path)
    {
        if (_textures.TryGetValue(path,out var texture)) return texture;
        using FileStream stream=File.OpenRead(Path.Combine("Content",path));
        texture=Texture2D.FromStream(GameStates.Global.Device,stream);
        var pixels=new col[texture.Width*texture.Height];texture.GetData(pixels);
        for(int i=0;i<pixels.Length;i++)pixels[i]=col.FromNonPremultiplied(pixels[i].R,pixels[i].G,pixels[i].B,pixels[i].A);
        texture.SetData(pixels);
        _textures.Add(path,texture); return texture;
    }
    // Invoked on the game thread after the previous frame has been submitted.
    // Decode completely before touching the live texture; failed previews keep it.
    internal void PreviewCloud(byte[] bytes)
    {
        CloudPreviewFile.ValidatePng(bytes);
        Texture2D? next = null;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            next = Texture2D.FromStream(GameStates.Global.Device, stream);
            if (next.Width <= 0 || next.Height <= 0 || next.Width > CloudPreviewFile.MaxDimension ||
                next.Height > CloudPreviewFile.MaxDimension || (long)next.Width * next.Height > CloudPreviewFile.MaxPixels)
                throw new InvalidDataException("Decoded cloud image exceeds the limit.");
            var pixels = new col[checked(next.Width * next.Height)];
            next.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = col.FromNonPremultiplied(pixels[i].R, pixels[i].G, pixels[i].B, pixels[i].A);
            next.SetData(pixels);
        }
        catch { next?.Dispose(); throw; }
        _textures.TryGetValue(CloudPreviewFile.Asset, out var previous);
        try { _textures[CloudPreviewFile.Asset] = next!; }
        catch { next?.Dispose(); throw; }
        try { previous?.Dispose(); }
        catch (Exception error) { DevelopmentRuntime.ReportException(error, "cloud-preview.dispose"); }
    }
    // Cache the two small premultiplied scrims with other canvas-owned GPU textures.
    public void Shade(float x, float y, float width, float height, col tint, bool vertical, float depth)
    {
        string key = vertical ? ":vertical-scrim" : ":horizontal-scrim";
        const int samples = 256;
        if (!_textures.TryGetValue(key, out var gradient))
        {
            gradient = new Texture2D(GameStates.Global.Device, vertical ? 1 : samples, vertical ? samples : 1);
            var pixels = new col[samples];
            for (int i = 0; i < samples; i++)
                pixels[i] = col.White * (i / (samples - 1f));
            gradient.SetData(pixels);
            _textures.Add(key, gradient);
        }
        Picture(gradient, x, y, width, height, tint, depth);
    }

    public void Box(float x,float y,float w,float h,col color,float depth=.10f)
    {
        if(_pixel is null) { _pixel=new(GameStates.Global.Device,1,1); _pixel.SetData(new[]{col.White}); }
        GameStates.Global.SpriteBatch.Draw(_pixel,new rect(Offset+new vec2(x,y)*Scale,new vec2(w,h)*Scale),null,color,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
    }
    public void Stroke(vec2 start, vec2 end, float width, col color)
    {
        if (_pixel is null) { _pixel = new(GameStates.Global.Device, 1, 1); _pixel.SetData(new[] { col.White }); }
        var delta = end - start;
        GameStates.Global.SpriteBatch.Draw(_pixel, new rect(Offset + start * Scale, new vec2(delta.Length(), width) * Scale),
            null, color, MathF.Atan2(delta.Y, delta.X), vec2.Zero, vec2.One, SpriteEffects.None, .10f);
    }

    public void Text(string text,float x,float y,float size=1,col? color=null,float depth=.05f)
    {
        vec2 position=Offset+new vec2(x,y)*Scale;
        position=new(MathF.Round(position.X),MathF.Round(position.Y));
        foreach(char character in text)if(character>='\u2E80'){size=MathF.Max(1,size);break;}
        // Unifont is built on a 32px atlas. Fractional reductions (for example 14.4px
        // quest hints) need coverage filtering; nearest sampling drops whole strokes.
        GameStates.Global.SpriteBatch.DrawString(Fonts.Unifont,text,position,color??Ink,0,vec2.Zero,size*Scale*16f/Fonts.Unifont.Font.LineSpacing,SpriteEffects.None,depth,Shaders.EffTransparent,SamplerState.LinearClamp);
    }
    private const string UiRoot = "Demo/Dawn/Art/UI/";
    public void Skin(string asset,float x,float y,float width,float height,float depth,col? tint=null)
    {
        string path=UiRoot+asset+"_9slice.png";
        int size=Texture(path).Width;
        int border=size==48?16:8;
        if(Texture(path).Height!=size||(size!=32&&size!=48))throw new InvalidDataException("Unsupported UI nine-slice: "+path);
        float bx=MathF.Min(border,width/2), by=MathF.Min(border,height/2);
        Span<float> dx=stackalloc float[] { x,x+bx,x+width-bx,x+width };
        Span<float> dy=stackalloc float[] { y,y+by,y+height-by,y+height };
        ReadOnlySpan<int> cut=stackalloc int[] {0,border,size-border,size};
        for(int row=0;row<3;row++) for(int colIndex=0;colIndex<3;colIndex++)
        {
            float w=dx[colIndex+1]-dx[colIndex], h=dy[row+1]-dy[row];
            if(w<=0||h<=0)continue;
            Picture(path,dx[colIndex],dy[row],w,h,tint,depth:depth,
                source:new rect(cut[colIndex],cut[row],cut[colIndex+1]-cut[colIndex],cut[row+1]-cut[row]));
        }
    }
    public void Button(string text,float x,float y,float w,Action action,bool enabled=true,string? iconItemId=null,string? interfaceIcon=null,string? shortcut=null)
    {
        vec2 mouse=(MouseSystem.RawPosition-Offset)/Scale;
        rect area=new(x,y,w,38);
        bool hover=enabled && area.Contains(mouse);
        bool pressed=hover && MouseSystem.IsLeftDown();
        Skin(!enabled?"btn_disabled":pressed?"btn_selected":hover?"btn_hover":"btn_normal",x,y,w,38,.08f);
        if(hover)
        {
            _frameHover=(x,y);
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            if(_lastHover!=_frameHover)_hoverStart=now;
            float t=ReduceMotion?1:Math.Clamp((float)System.Diagnostics.Stopwatch.GetElapsedTime(_hoverStart,now).TotalSeconds/.12f,0,1);
            float width=(w-16)*(1-(1-t)*(1-t));
            if(width>0)Box(x+8,y+34,width,1,Jade*.7f,.07f);
        }
        if(pressed&&!ReduceMotion)y+=1;
        bool icon=iconItemId is not null&&ItemIcon(iconItemId,x+8,y+5,28,28,enabled?col.White:col.White*.45f,.04f);
        if(interfaceIcon is not null)
            Picture(UiRoot+"ui_"+interfaceIcon+".png",x+5,y+6,24,24,enabled?col.White:col.White*.45f,.04f);
        Text(text,x+(icon?46:interfaceIcon is null?12:30),y+10,1,enabled?Ink:Muted,.04f);
        if(shortcut is not null)Text(shortcut,x+w-13,y+23,.7f,enabled?Amber:Muted,.035f);
        if(enabled) _buttons.Add((area,action));
    }
    public void Picture(string path,float x,float y,float w,float h,col? tint=null,float depth=.06f,rect? source=null)
        => GameStates.Global.SpriteBatch.Draw(Texture(path),new rect(Offset+new vec2(x,y)*Scale,new vec2(w,h)*Scale),source,tint??col.White,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
    public void Picture(Texture2D texture,float x,float y,float w,float h,col? tint=null,float depth=.06f)
        => GameStates.Global.SpriteBatch.Draw(texture,new rect(Offset+new vec2(x,y)*Scale,new vec2(w,h)*Scale),null,tint??col.White,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
    public bool HasItemIcon(string itemId)=>_itemIcons.TryGet(itemId,out _);
    public bool ItemIcon(string itemId,float x,float y,float width,float height,col? tint=null,float depth=.012f)
    {
        if(width<=0||height<=0||!_itemIcons.TryGet(itemId,out var icon))return false;
        float fit=MathF.Min(width/icon.SourceWidth,height/icon.SourceHeight);
        float actualWidth=icon.SourceWidth*fit,actualHeight=icon.SourceHeight*fit;
        vec2 position=Offset+new vec2(x+(width-actualWidth)*.5f,y+(height-actualHeight)*.5f)*Scale;
        position=new(MathF.Round(position.X),MathF.Round(position.Y));
        GameStates.Global.SpriteBatch.Draw(icon.Texture,new rect(position,new vec2(actualWidth,actualHeight)*Scale),null,tint??col.White,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
        return true;
    }
    public void Dispose()
    {
        foreach(var texture in _textures.Values)texture.Dispose();
        _textures.Clear(); _itemIcons.Dispose(); _pixel?.Dispose(); _pixel=null;
    }
}
