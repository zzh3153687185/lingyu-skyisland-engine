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
    public float Scale { get; private set; } = 1;
    public vec2 Offset { get; private set; }
    public static readonly col Ink = new(224,231,213), Muted = new(151,172,160), Jade = new(94,190,170), Amber = new(233,181,91);
    public static readonly col PanelFill = new(12,28,32,235), PanelEdge = new(46,78,76), Danger = new(226,96,78), Disabled = new(104,120,115);
    public void Begin()
    {
        var size = GameStates.Global.Window.Size;
        Scale = MathF.Min(size.X/1280f, size.Y/720f);
        Offset = (size - new vec2(1280,720)*Scale)*.5f;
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
    public void Box(float x,float y,float w,float h,col color,float depth=.10f)
    {
        if(_pixel is null) { _pixel=new(GameStates.Global.Device,1,1); _pixel.SetData(new[]{col.White}); }
        GameStates.Global.SpriteBatch.Draw(_pixel,new rect(Offset+new vec2(x,y)*Scale,new vec2(w,h)*Scale),null,color,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
    }
    /// <summary>Frame drawn inside the same device rectangle as <see cref="Box"/>, at least one device pixel thick at any window scale.</summary>
    public void Outline(float x,float y,float w,float h,col color,float depth=.10f,float thickness=1)
    {
        var area=new rect(Offset+new vec2(x,y)*Scale,new vec2(w,h)*Scale).ToRectangle();
        int t=Math.Max(1,(int)MathF.Round(thickness*Scale));
        if(area.Width<=t*2||area.Height<=t*2)return;
        void Edge(int left,int top,int width,int height)
            =>GameStates.Global.SpriteBatch.Draw(_pixel,new Microsoft.Xna.Framework.Rectangle(left,top,width,height),null,color,0,vec2.Zero,vec2.One,SpriteEffects.None,depth);
        if(_pixel is null) { _pixel=new(GameStates.Global.Device,1,1); _pixel.SetData(new[]{col.White}); }
        Edge(area.X,area.Y,area.Width,t);Edge(area.X,area.Bottom-t,area.Width,t);
        Edge(area.X,area.Y+t,t,area.Height-t*2);Edge(area.Right-t,area.Y+t,t,area.Height-t*2);
    }
    public void Panel(float x,float y,float w,float h,col? fill=null,float depth=.10f)
    {
        Box(x,y,w,h,fill??PanelFill,depth);Outline(x,y,w,h,PanelEdge,depth);
    }
    public bool IsPointerInside(float x,float y,float w,float h)
        => new rect(x,y,w,h).Contains((MouseSystem.RawPosition-Offset)/Scale);
    public void Text(string text,float x,float y,float size=1,col? color=null,float depth=.05f)
    {
        vec2 position=Offset+new vec2(x,y)*Scale;
        position=new(MathF.Round(position.X),MathF.Round(position.Y));
        foreach(char character in text)if(character>='\u2E80'){size=MathF.Max(1,size);break;}
        // Unifont is built on a 32px atlas. Fractional reductions (for example 14.4px
        // quest hints) need coverage filtering; nearest sampling drops whole strokes.
        GameStates.Global.SpriteBatch.DrawString(Fonts.Unifont,text,position,color??Ink,0,vec2.Zero,size*Scale*16f/Fonts.Unifont.Font.LineSpacing,SpriteEffects.None,depth,Shaders.EffTransparent,SamplerState.LinearClamp);
    }
    public void Button(string text,float x,float y,float w,Action action,bool enabled=true,string? iconItemId=null)
    {
        vec2 mouse=(MouseSystem.RawPosition-Offset)/Scale;
        rect area=new(x,y,w,38);
        Box(x,y,w,38,enabled?(area.Contains(mouse)?new col(47,91,84):new col(30,58,55)):new col(29,37,38),.08f);
        Box(x,y,w,2,enabled?Jade:new col(65,77,75),.07f);
        bool icon=iconItemId is not null&&ItemIcon(iconItemId,x+8,y+5,28,28,enabled?col.White:col.White*.45f,.04f);
        Text(text,x+(icon?46:12),y+10,1,enabled?Ink:Muted,.04f);
        if(enabled) _buttons.Add((area,action));
    }
    /// <summary>
    /// In-session button with explicit hover, pressed, selected and disabled states.
    /// The title menu keeps <see cref="Button"/> so its look does not change.
    /// </summary>
    public void ActionButton(string text,float x,float y,float w,Action action,bool enabled=true,string? iconItemId=null,bool selected=false)
    {
        rect area=new(x,y,w,38);
        bool hover=enabled&&IsPointerInside(x,y,w,38),pressed=hover&&MouseSystem.IsLeftDown();
        col fill=!enabled?new col(22,32,34):pressed?new col(22,46,44):hover?new col(47,91,84):selected?new col(40,78,72):new col(30,58,55);
        Box(x,y,w,38,fill,.08f);
        if(enabled)Box(x,y,w,2,selected?Amber:Jade,.07f);
        if(hover)Outline(x,y,w,38,Jade,.07f);
        else if(selected)Outline(x,y,w,38,enabled?Amber:Disabled,.07f);
        else if(!enabled)Outline(x,y,w,38,new col(40,52,54),.07f);
        float push=pressed?1:0;
        bool icon=iconItemId is not null&&ItemIcon(iconItemId,x+8,y+5+push,28,28,enabled?col.White:col.White*.45f,.04f);
        Text(text,x+(icon?46:12),y+10+push,1,enabled?Ink:Disabled,.04f);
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
