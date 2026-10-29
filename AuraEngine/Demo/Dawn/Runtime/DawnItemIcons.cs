using AuraEngine.Framework;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

internal readonly record struct DawnItemIcon(Texture2D Texture, int SourceWidth, int SourceHeight);

/// <summary>Candidate UI art only. No item state, hit targets, or world rendering.</summary>
internal sealed class DawnItemIcons : IDisposable
{
    internal const string AtlasPath = "Demo/Dawn/Art/items-atlas-v1.png";
    private const int MaximumIconPixels = 64;
    private readonly record struct Source(string Path, int Column = -1, int Row = -1, int Top = -1, int Bottom = -1);
    private static readonly IReadOnlyDictionary<string,Source> Sources = new Dictionary<string,Source>(StringComparer.Ordinal)
    {
        ["dawn.wood"] = new("Textures/item_oak_log.png"),
        ["dawn.stone"] = new("Textures/item_gravel.png"),
        ["dawn.herb"] = new("Textures/item_flower_blue.png"),
        ["dawn.copper_ore"] = new("Demo/Dawn/Art/copper-ore-v1.png"),
        ["dawn.spirit_crystal"] = new("Demo/Dawn/Art/spirit-crystal-v1.png"),
        ["dawn.glider"] = new("Demo/Dawn/Art/glider-v1.png"),
        ["dawn.book"] = new("Demo/Dawn/Art/book-v1.png"),
        ["dawn.polyhedron_key"] = new("Demo/Dawn/Art/ancient-key-v1.png"),
        ["dawn.ancient_talisman"] = new("Demo/Dawn/Art/ancient-talisman-v1.png"),
        ["dawn.furnace"] = new("Demo/Dawn/Art/furnace-topdown-v3.png"),
        ["dawn.spirit_collector"] = new("Demo/Dawn/Art/collector-topdown-v4.png"),
        ["dawn.miner"] = new("Demo/Dawn/Art/miner-topdown-v3.png"),
        ["dawn.press"] = new("Demo/Dawn/Art/press-topdown-v2.png"),
        ["dawn.assembler"] = new("Demo/Dawn/Art/assembler-topdown-v2.png"),
        ["dawn.chest"] = new("Demo/Dawn/Art/chest-topdown-v2.png"),
        ["dawn.copper_ingot"] = new(AtlasPath,0,0),
        ["dawn.copper_plate"] = new(AtlasPath,1,0),
        ["dawn.machine_part"] = new(AtlasPath,2,0),
        ["dawn.berry"] = new(AtlasPath,0,1),
        ["dawn.healing_paste"] = new(AtlasPath,1,1),
        // The generated battery crest crosses the mathematical row boundary.
        // Cut both right-hand cells through the inspected empty band, not an object.
        ["dawn.crude_tool"] = new(AtlasPath,2,1,418,815),
        ["dawn.stone_blade"] = new(AtlasPath,0,2),
        ["dawn.copper_blade"] = new(AtlasPath,1,2),
        ["dawn.spirit_battery"] = new(AtlasPath,2,2,815,1254)
    };
    private readonly Dictionary<string,DawnItemIcon> _icons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loadedPaths = new(StringComparer.Ordinal);

    public bool TryGet(string itemId, out DawnItemIcon icon)
    {
        if (_icons.TryGetValue(itemId,out icon)) return true;
        if (!Sources.TryGetValue(itemId,out var source)) return false;
        if (_loadedPaths.Add(source.Path)) Load(source.Path);
        return _icons.TryGetValue(itemId,out icon);
    }

    private void Load(string path)
    {
        string filename=Path.Combine("Content",path);
        if (!File.Exists(filename))
        {
            Trace.TraceWarning("Dawn item icon missing; retaining item text: {0}",filename);
            return;
        }
        try
        {
            using var stream=File.OpenRead(filename);
            using var sourceTexture=Texture2D.FromStream(GameStates.Global.Device,stream);
            bool atlas=path==AtlasPath;
            if (atlas&&(sourceTexture.Width!=1254||sourceTexture.Height!=1254))
            {
                Trace.TraceWarning("Dawn item atlas size changed; refusing unverified cells: {0}",filename);
                return;
            }
            var pixels=new col[sourceTexture.Width*sourceTexture.Height];
            sourceTexture.GetData(pixels);
            bool generated=path.StartsWith("Demo/",StringComparison.Ordinal);
            foreach (var entry in Sources)
            {
                if (entry.Value.Path!=path) continue;
                var source=entry.Value;
                var cell=new Rectangle(0,0,sourceTexture.Width,sourceTexture.Height);
                if (atlas)
                {
                    if (source.Column is <0 or >2||source.Row is <0 or >2) continue;
                    int left=sourceTexture.Width*source.Column/3,right=sourceTexture.Width*(source.Column+1)/3;
                    int top=source.Top>=0?source.Top:sourceTexture.Height*source.Row/3;
                    int bottom=source.Bottom>=0?source.Bottom:sourceTexture.Height*(source.Row+1)/3;
                    cell=new Rectangle(left,top,right-left,bottom-top);
                    if (TouchesCellBorder(pixels,sourceTexture.Width,cell))
                    {
                        Trace.TraceWarning("Dawn item cell crosses its boundary; retaining text: {0}",entry.Key);
                        continue;
                    }
                }
                Rectangle bounds=OpaqueBounds(pixels,sourceTexture.Width,cell,generated);
                if (bounds.Width==0||bounds.Height==0)
                {
                    Trace.TraceWarning("Dawn item icon cell empty; retaining item text: {0}",entry.Key);
                    continue;
                }
                float scale=MathF.Min(1,(float)MaximumIconPixels/Math.Max(bounds.Width,bounds.Height));
                int width=Math.Max(1,(int)MathF.Round(bounds.Width*scale));
                int height=Math.Max(1,(int)MathF.Round(bounds.Height*scale));
                var iconPixels=new col[width*height];
                for (int y=0;y<height;y++)
                    for (int x=0;x<width;x++)
                    {
                        int sx=bounds.X+Math.Min(bounds.Width-1,(int)((x+.5)*bounds.Width/width));
                        int sy=bounds.Y+Math.Min(bounds.Height-1,(int)((y+.5)*bounds.Height/height));
                        col pixel=pixels[sy*sourceTexture.Width+sx];
                        iconPixels[y*width+x]=generated
                            ?pixel.A<220?col.Transparent:new col(pixel.R,pixel.G,pixel.B,(byte)255)
                            :col.FromNonPremultiplied(pixel.R,pixel.G,pixel.B,pixel.A);
                    }
                var texture=new Texture2D(GameStates.Global.Device,width,height);
                texture.SetData(iconPixels);
                _icons.Add(entry.Key,new(texture,bounds.Width,bounds.Height));
            }
        }
        catch (IOException exception)
        {
            Trace.TraceWarning("Dawn item icon unavailable; retaining item text: {0}: {1}",filename,exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            Trace.TraceWarning("Dawn item icon inaccessible; retaining item text: {0}: {1}",filename,exception.Message);
        }
    }

    private static Rectangle OpaqueBounds(col[] pixels,int width,Rectangle cell,bool generated)
    {
        int left=cell.Right,top=cell.Bottom,right=-1,bottom=-1;
        for (int y=cell.Top;y<cell.Bottom;y++)
            for (int x=cell.Left;x<cell.Right;x++)
                if (generated?pixels[y*width+x].A>=220:pixels[y*width+x].A>0)
                {left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
        return right<left?Rectangle.Empty:new Rectangle(left,top,right-left+1,bottom-top+1);
    }

    private static bool TouchesCellBorder(col[] pixels,int width,Rectangle cell)
    {
        for (int x=cell.Left;x<cell.Right;x++)
            if (pixels[cell.Top*width+x].A>=220||pixels[(cell.Bottom-1)*width+x].A>=220) return true;
        for (int y=cell.Top;y<cell.Bottom;y++)
            if (pixels[y*width+cell.Left].A>=220||pixels[y*width+cell.Right-1].A>=220) return true;
        return false;
    }

    public void Dispose()
    {
        foreach (var icon in _icons.Values) icon.Texture.Dispose();
        _icons.Clear();_loadedPaths.Clear();
    }
}

