using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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
        private void Prop(string id,string texture,double x,double y,float width,float height,rect? source=null,bool preserveAspect=false)
        {
            if(!_props.TryGetValue(id,out var entity))
            {entity=SceneData.World.DataBuffers.Entities.Create<IEntityData>(_template,new((float)x,(float)y));_props.Add(id,entity);}
            var data=entity.Data;data.Location=new((float)x,(float)y);
            var tex=GetTexture(texture);data.UIData.UITexture=tex;
            var bounds=source??_opaqueBounds[texture];
            data.UIData.UICoordSourceXY=bounds;
            if(preserveAspect)
            {
                var fit=DawnArtProjection.Fit(width,height,bounds.Width,bounds.Height);
                width=fit.X;height=fit.Y;
            }
            data.UIData.UISize=new(width,height);data.UIData.UVAnchor=new(.5f,1);
            data.UIData.ZOffset=-.1f;data.UIData.ZMode=ZMode.Vertical;
        }
        public rect DeviceBounds(Simulation.DawnDeviceState device)
        {
            var type = session._catalog.Devices[device.TypeId];
            string texture = "Demo/Dawn/Art/" + DawnArtProjection.DeviceAsset(device.TypeId) + ".png";
            GetTexture(texture);
            var opaque = _opaqueBounds[texture];
            var size = DawnArtProjection.Fit(type.Width, type.Height + 1, opaque.Width, opaque.Height);
            double x = _props.TryGetValue(device.Id, out var prop) ? prop.Data.Location.X : device.X + type.Width * .5;
            return new rect((float)x - size.X * .5f, device.Y + type.Height - size.Y, size.X, size.Y);
        }

        public override void Update(IFrameEventArgs args)
        {
            foreach(var prop in _props.Values)prop.Data.UIData.UITexture=null;
            Prop("landmark.cave","Demo/Dawn/Art/cave-topdown-v2.png",-18,-13,6,4,preserveAspect:true);
            // The opening by the book is not the sealed west side door. Give the
            // interaction at (-23,-12) a smaller entrance recessed one tile north,
            // so the player at the interaction point sorts in front of its frame.
            Prop("landmark.cave.side-door","Demo/Dawn/Art/cave-topdown-v2.png",-23,-13,3.2f,2.1f,preserveAspect:true);
            Prop("landmark.cave.approach.1","Textures/over_gravel0.png",-20.4,-11.7,.7f,.32f);
            Prop("landmark.cave.approach.2","Textures/over_gravel1.png",-21.7,-11.9,.65f,.3f);
            if(!session._save.SealOpen)
                // Small, fixed to the door face; not a second key on the ground.
                Prop("landmark.cave.seal","Demo/Dawn/Art/ancient-key-v1.png",-23,-12.95,.64f,.66f);
            else
            {
                Prop("landmark.cave.chamber.step","Textures/over_gravel0.png",-24.5,-11.9,.75f,.32f);
                Prop("landmark.cave.reliquary","Textures/over_gravel1.png",-26,-12.08,1.1f,.42f);
            }
            Prop("landmark.workshop","Demo/Dawn/Art/workshop-topdown-v3.png",-2,-2,5,4,preserveAspect:true);
            // Ancient arrays are flat ground art at their actual interaction anchors.
            foreach(var scenery in DawnScenery.Props)
            {
                // Keep the sealed door and talisman clear of small decorative props.
                if(DawnScenery.OverlapsPoint(scenery,-23,-12,1.6)||DawnScenery.OverlapsPoint(scenery,-26,-12,1.6))continue;
                // Understory can remain around plants that were previously scenery.
                if(session._save.ResourceNodes.Values.Any(n=>!DawnScenery.TryGetResourcePlacement(n.Id,out _)&&DawnScenery.OverlapsPoint(scenery,n.X,n.Y)))continue;
                if(session._sim.State.Devices.Values.Any(d=>DawnScenery.OverlapsFootprint(scenery,d.X,d.Y,session._catalog.Devices[d.TypeId].Width,session._catalog.Devices[d.TypeId].Height)))continue;
                Prop(scenery.Id,scenery.Texture,scenery.X,scenery.Y,scenery.Width,scenery.Height);
            }
            foreach(var node in session._save.ResourceNodes.Values)
            {
                if(!session.IsResourceAvailable(node))continue;
                if(DawnHerbs.Placements.TryGetValue(node.Id,out var herb))
                {
                    Prop(node.Id,herb.Texture,node.X,node.Y,herb.Width,herb.Height);
                    continue;
                }
                if(node.ItemId==DawnTrees.WoodItemId)
                {
                    var (width,height)=DawnTrees.Size(node.Id);
                    Prop(node.Id,DawnTrees.Texture,node.X,node.Y,width,height);
                    continue;
                }
                string tex=node.ItemId switch
                {
                    "dawn.stone"=>"Textures/item_gravel.png",
                    "dawn.copper_ore"=>"Demo/Dawn/Art/copper-ore-v1.png",
                    DawnHerbs.ItemId=>DawnHerbs.Texture,
                    "dawn.spirit_crystal"=>"Demo/Dawn/Art/spirit-crystal-v1.png",
                    _=>"Textures/over_flower_red.png"
                };
                if(node.ItemId=="dawn.stone")
                    // A recognizable pile, cropped to opaque pixels; keep its foot and gather target unchanged.
                    Prop(node.Id,tex,node.X,node.Y,1.2f,.8f,new rect(2,7,28,18),preserveAspect:true);
                else
                    Prop(node.Id,tex,node.X,node.Y,1,1);
            }
            foreach(var device in session._sim.State.Devices.Values)
            {
                var type=session._catalog.Devices[device.TypeId];
                string asset=DawnArtProjection.DeviceAsset(device.TypeId);
                double sway=device.Status==Simulation.DawnDeviceStatus.Working?Math.Sin(args.SceneTime*.8)*.025:0;
                Prop(device.Id,"Demo/Dawn/Art/"+asset+".png",device.X+type.Width*.5+sway,device.Y+type.Height,type.Width,type.Height+1,
                    preserveAspect:true);
            }
            if(session._flying)
                Prop("equipment.glider","Demo/Dawn/Art/glider-v1.png",session.Position.X,session.Position.Y-.35,3.5f,1.35f+(float)Math.Sin(args.SceneTime*.16)*.12f);
            if(!session._save.BookAcquired)Prop("book","Demo/Dawn/Art/book-v1.png",-18,-12,.7f,.7f);
            if(!session._save.BookAcquired)Prop("elder","Demo/Dawn/Art/elder-v1.png",-16.5,-12,.85f,2);
            else Prop("elder.home","Demo/Dawn/Art/elder-v1.png",-2,0,.85f,2);
            foreach(var enemy in session._save.EnemyStates.Values)
            {
                bool guardian=enemy.TypeId=="dawn.enemy.guardian";
                if(enemy.Defeated)
                {if(guardian&&!enemy.DropClaimed)Prop(enemy.Id+".key","Demo/Dawn/Art/ancient-key-v1.png",enemy.X,enemy.Y,.98f,1);continue;}
                string phase=session._brains.TryGetValue(enemy.Id,out var brain)?brain.Phase:"idle";
                double bounce=phase=="idle"?Math.Sin(args.SceneTime*.18+enemy.X)*.045:phase=="charge"?Math.Sin(args.SceneTime*.9)*.10:0;
                float width=guardian?2:1.1f,height=guardian?2.7f:.85f;
                if(phase=="windup"){width*=1.10f;height*=.90f;}
                if(phase=="recover"){width*=.96f;height*=.96f;}
                if(brain?.HitSeconds>0){width*=1.12f;height*=.92f;}
                Prop(enemy.Id,"Demo/Dawn/Art/"+(guardian?"guardian-v1.png":"mossling-v1.png"),enemy.X,enemy.Y+bounce,width,height);
            }
            if(session._save.Grave is { } grave)Prop("grave","Textures/item_gravel.png",grave.X,grave.Y,1,1);
            if(session._save.SealOpen&&!session._save.TalismanClaimed)Prop("talisman","Demo/Dawn/Art/ancient-talisman-v1.png",-26,-12,.48f,1.2f);
        }
        public override void Draw(IFrameEventArgs args)
        {
            // World objects use the engine entity renderer, lighting and shadow pipeline.
            // Port/path and combat telegraphs are drawn in the HUD using the same camera projection.
        }
    }
}
