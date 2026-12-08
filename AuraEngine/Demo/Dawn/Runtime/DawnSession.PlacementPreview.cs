using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private sealed record PlacementView(DawnDeviceDefinition Type,string InstanceId,int Sequence,int X,int Y,string Region,string Area,bool OnCopperDeposit,DawnActionResult Check);
    private readonly Dictionary<string,(Texture2D Texture,rect Source)> _placementTextures=new();
    private bool _placementCleanupRegistered;

    private PlacementView? InspectPlacement(vec2 point)
    {
        if(_placingType is null||!_catalog.Devices.TryGetValue(_placingType,out var type)
            ||!float.IsFinite(point.X)||!float.IsFinite(point.Y)||point.X<int.MinValue||point.Y<int.MinValue
            ||(double)point.X+type.Width>int.MaxValue||(double)point.Y+type.Height>int.MaxValue)return null;
        int x=(int)Math.Floor(point.X),y=(int)Math.Floor(point.Y),sequence=_deviceSequence;
        string id;do{id="dawn.placed."+(++sequence);}while(_sim.State.Devices.ContainsKey(id));
        string? geometry=PlacementGeometryRejection(x,y,type.Width,type.Height,Position,_save.SealOpen);
        string region=DawnMap.Region(x+type.Width*.5,y+type.Height*.5),area=DawnMap.Area(x);
        bool ore=DawnMap.CopperDeposit(x,y);
        var check=geometry is null?_sim.CheckPlaceDevice(type.Id,id,x,y,region,area,ore):DawnActionResult.Fail(geometry,PlacementFailureText(geometry));
        return new(type,id,sequence,x,y,region,area,ore,check);
    }

    // Only selects the first explanation. Keep the original arithmetic, cell centres
    // and strict player-margin comparisons; only the centre-distance limit is updated.
    internal static string? PlacementGeometryRejection(int x,int y,int width,int height,vec2 position,bool sealOpen)
    {
        if(!(Distance(x+width*.5,y+height*.5,position)<=6))return "placement_center_distance";
        for(int py=y;py<y+height;py++)for(int px=x;px<x+width;px++)
            if(!DawnMap.Walkable(px+.5,py+.5,sealOpen))return "placement_ground_incomplete";
        if(position.X>x-.3&&position.X<x+width+.3&&position.Y>y-.3&&position.Y<y+height+.3)
            return "placement_player_occupied";
        return null;
    }
    private static bool IsPlacementGeometryFailure(string code)
        =>code is "placement_center_distance" or "placement_ground_incomplete" or "placement_player_occupied";
    private static string PlacementFailureText(string code)
    {
        string key="Error_"+code,text=DawnText.Get(key);
        return text==key?DawnText.Get("Error_unknown"):text;
    }
    private static string PlacementFeedback(DawnActionResult check)
        =>check.Success?DawnText.Get("PlacementReady"):PlacementFailureText(check.Code);
    private (Texture2D Texture,rect Source) PlacementTexture(string typeId)
    {
        string asset=DawnArtProjection.DeviceAsset(typeId);
        if(_placementTextures.TryGetValue(asset,out var found))return found;
        if(!_placementCleanupRegistered)
        {
            _placementCleanupRegistered=true;
            Destroy+=(_,_)=>{foreach(var value in _placementTextures.Values)value.Texture.Dispose();_placementTextures.Clear();};
        }
        using var stream=File.OpenRead(Path.Combine("Content","Demo","Dawn","Art",asset+".png"));
        Texture2D texture=Texture2D.FromStream(GameStates.Global.Device,stream);
        var pixels=new col[texture.Width*texture.Height];texture.GetData(pixels);
        int left=texture.Width,top=texture.Height,right=-1,bottom=-1;
        for(int i=0;i<pixels.Length;i++)
        {
            pixels[i]=pixels[i].A<220?col.Transparent:new col(pixels[i].R,pixels[i].G,pixels[i].B,(byte)255);
            if(pixels[i].A==0)continue;
            left=Math.Min(left,i%texture.Width);right=Math.Max(right,i%texture.Width);top=Math.Min(top,i/texture.Width);bottom=Math.Max(bottom,i/texture.Width);
        }
        texture.SetData(pixels);
        var source=right>=left?new rect(left,top,right-left+1,bottom-top+1):new rect(0,0,texture.Width,texture.Height);
        return _placementTextures[asset]=(texture,source);
    }
    private void PlacementEdge(vec2 first,vec2 second,col color)
        =>DrawingUtil.DrawLine(_canvas.Offset+first*_canvas.Scale,_canvas.Offset+second*_canvas.Scale,2*_canvas.Scale,color,.04f,Textures.PixUnit);
    private PlacementView? ResolvePlacementPreview()
    {
        if(_placingType is null||_overlay.Length>0||_flying)return null;
        return InspectPlacement(SceneData.PlayerController.MouseHandler.WorldPosition);
    }
    private void DrawPlacementPreview(PlacementView? placement)
    {
        if(placement is null)return;
        col color=placement.Check.Success?DawnCanvas.Jade:new col(232,109,91);
        for(int y=placement.Y;y<placement.Y+placement.Type.Height;y++)for(int x=placement.X;x<placement.X+placement.Type.Width;x++)
        {
            vec2 a=Project(x,y),b=Project(x+1,y),c=Project(x+1,y+1),d=Project(x,y+1);
            PlacementEdge(a,b,color);PlacementEdge(b,c,color);PlacementEdge(c,d,color);PlacementEdge(d,a,color);
        }
        var art=PlacementTexture(placement.Type.Id);
        vec2 anchor=Project(placement.X+placement.Type.Width*.5,placement.Y+placement.Type.Height);
        float cellWidth=(Project(1,0)-Project(0,0)).Length(),cellHeight=(Project(0,1)-Project(0,0)).Length();
        vec2 size=DawnArtProjection.Fit(placement.Type.Width*cellWidth,(placement.Type.Height+1)*cellHeight,art.Source.Width,art.Source.Height);
        vec2 position=anchor-new vec2(size.X*.5f,size.Y);
        GameStates.Global.SpriteBatch.Draw(art.Texture,new rect(_canvas.Offset+position*_canvas.Scale,size*_canvas.Scale),art.Source,color*.48f,0,vec2.Zero,vec2.One,SpriteEffects.None,.045f);
        string reason=PlacementFeedback(placement.Check);
        rect infoArea=DawnHudLayout.PlacementInfo;
        _canvas.Box(infoArea.X,infoArea.Y,infoArea.Width,infoArea.Height,new col(12,28,32,240),.035f);
        _canvas.HitArea(infoArea.X,infoArea.Y,infoArea.Width,infoArea.Height,()=>{});
        string footprint = DawnText.Format("PlacementFootprint",placement.Type.Name,placement.Type.Width,placement.Type.Height,placement.X,placement.Y);
        if (placement.Check.Success)
        {
            if (placement.Type.Id == "dawn.device.spirit_collector")
                footprint += DawnText.Format("PlacementTowerSupply", _catalog.Regions[placement.Region].EnergySupplyPerSecond);
            else if (placement.Type.Id != "dawn.device.chest")
                footprint += DawnText.Get(HasCollectorCoverage(placement.Area, placement.X + placement.Type.Width * .5,
                    placement.Y + placement.Type.Height * .5) ? "PlacementInsidePower" : "PlacementOutsidePower");
        }
        _canvas.Text(FitUiText(footprint,630),365,574,1,color,.03f);
        _canvas.Text(FitUiText(reason,630),365,598,1,color,.03f);
    }
}
