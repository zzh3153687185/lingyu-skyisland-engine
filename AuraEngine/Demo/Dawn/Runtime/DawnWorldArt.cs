using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed class DawnPropData : EntityData { }
public sealed class DawnPropTemplate : EntityTemplate
{
    public override bool Persistent => false;
    public DawnPropTemplate(){EntityDataType=typeof(DawnPropData);}
    public override EntityData CreateEntityData(World world)=>new DawnPropData{TemplateId=GetId(world.WorldTables)};
    public override void UIUpdate(IWorldEntity self,IUIUpdateArgs args){ }
    public override void Delete(IWorldEntity self){ }
    public override void Behave(IWorldEntity self,World world){ }
}

public sealed partial class DawnSession
{
    private sealed class DawnWorldArt(DawnSession session) : GameEntity<IWorldSceneData>
    {
        private readonly DawnPropTemplate _template=new();
        private readonly Dictionary<string,IWorldEntity<IEntityData>> _props=new();
        private readonly Dictionary<string,Texture2D> _textures=new();
        private readonly Dictionary<string,rect> _opaqueBounds=new();
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            Destroy+=(_,_)=>{foreach(var texture in _textures.Values)texture.Dispose();_textures.Clear();};
        }
        private Texture2D GetTexture(string path)
        {
            if(_textures.TryGetValue(path,out var result))return result;
            using var stream=File.OpenRead(Path.Combine("Content",path));
            result=Texture2D.FromStream(GameStates.Global.Device,stream);
            // PNG files are straight-alpha; the engine's AlphaBlend expects premultiplied data.
            // Generated props use a hard alpha cutoff on import to reject faint edge halos.
            var pixels=new col[result.Width*result.Height];result.GetData(pixels);
            bool generated=path.StartsWith("Demo/",StringComparison.Ordinal);
            int minX=result.Width,minY=result.Height,maxX=-1,maxY=-1;
            for(int i=0;i<pixels.Length;i++)
            {
                pixels[i]=generated?(pixels[i].A<220?col.Transparent:new col(pixels[i].R,pixels[i].G,pixels[i].B,(byte)255))
                    :col.FromNonPremultiplied(pixels[i].R,pixels[i].G,pixels[i].B,pixels[i].A);
                if(pixels[i].A>0){minX=Math.Min(minX,i%result.Width);maxX=Math.Max(maxX,i%result.Width);minY=Math.Min(minY,i/result.Width);maxY=Math.Max(maxY,i/result.Width);}
            }
            _opaqueBounds[path]=generated&&maxX>=minX?new rect(minX,minY,maxX-minX+1,maxY-minY+1):new rect(0,0,result.Width,result.Height);
            result.SetData(pixels);_textures.Add(path,result);return result;
        }
        private void Prop(string id,string texture,double x,double y,float width,float height,rect? source=null)
        {
            if(!_props.TryGetValue(id,out var entity))
            {entity=SceneData.World.DataBuffers.Entities.Create<IEntityData>(_template,new((float)x,(float)y));_props.Add(id,entity);}
            var data=entity.Data;data.Location=new((float)x,(float)y);
            var tex=GetTexture(texture);data.UIData.UITexture=tex;
            data.UIData.UICoordSourceXY=source??_opaqueBounds[texture];
            data.UIData.UISize=new(width,height);data.UIData.UVAnchor=new(.5f,1);
            data.UIData.ZOffset=-.1f;data.UIData.ZMode=ZMode.Vertical;
        }
        public override void Update(IFrameEventArgs args)
        {
            foreach(var prop in _props.Values)prop.Data.UIData.UITexture=null;
            foreach(var node in session._save.ResourceNodes.Values)
            {
                if(node.Remaining<=0)continue;
                string tex=node.ItemId switch
                {
                    "dawn.wood"=>"Textures/over_oak_tree.png",
                    "dawn.stone" or "dawn.copper_ore"=>"Textures/over_gravel0.png",
                    "dawn.herb"=>"Textures/over_flower_blue.png",
                    "dawn.spirit_crystal"=>"Textures/item_spatial_ring.png",
                    _=>"Textures/over_flower_red.png"
                };
                Prop(node.Id,tex,node.X,node.Y,node.ItemId=="dawn.wood"?2:1,node.ItemId=="dawn.wood"?3:1);
            }
            foreach(var device in session._sim.State.Devices.Values)
            {
                var type=session._catalog.Devices[device.TypeId];
                string asset=device.TypeId.Split('.')[^1] switch
                { "spirit_collector"=>"collector-sample-v2", "furnace"=>"furnace-v1", "miner"=>"miner-v1", "press"=>"press-v1", "assembler"=>"assembler-v1", _=>"chest-v1" };
                double sway=device.Status==Simulation.DawnDeviceStatus.Working?Math.Sin(args.SceneTime*.8)*.025:0;
                Prop(device.Id,"Demo/Dawn/Art/"+asset+".png",device.X+type.Width*.5+sway,device.Y+type.Height,type.Width,type.Height+1);
            }
            if(!session._save.BookAcquired)Prop("book","Textures/item_spatial_ring.png",-18,-12,.7f,.7f);
            if(!session._save.BookAcquired)Prop("elder","Demo/Dawn/Art/elder-v1.png",-16.5,-12,.85f,2);
            else Prop("elder.home","Demo/Dawn/Art/elder-v1.png",-2,0,.85f,2);
            foreach(var enemy in session._save.EnemyStates.Values)
            {
                bool guardian=enemy.TypeId=="dawn.enemy.guardian";
                if(enemy.Defeated)
                {if(guardian&&!enemy.DropClaimed)Prop(enemy.Id+".key","Textures/item_spatial_ring.png",enemy.X,enemy.Y,1,1);continue;}
                Prop(enemy.Id,"Textures/over_gravel1.png",enemy.X,enemy.Y,guardian?2:1,guardian?2:1);
            }
            if(session._save.Grave is { } grave)Prop("grave","Textures/item_gravel.png",grave.X,grave.Y,1,1);
            if(session._save.SealOpen&&!session._save.TalismanClaimed)Prop("talisman","Textures/item_spatial_ring.png",-26,-12,1,1);
        }
        public override void Draw(IFrameEventArgs args)
        {
            // World objects use the engine entity renderer, lighting and shadow pipeline.
            // Port/path and combat telegraphs are drawn in the HUD using the same camera projection.
        }
    }
}
