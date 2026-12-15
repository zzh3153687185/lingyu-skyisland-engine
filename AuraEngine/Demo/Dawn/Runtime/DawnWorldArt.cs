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
        private readonly Dictionary<string,rect> _atlasCellBounds=new(StringComparer.Ordinal);
        private Texture2D? _spiritMoteTexture;
        private Texture2D? _waterStreakTexture;
        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            _spiritMoteTexture = CreateSoftGlowTexture(GameStates.Global.Device, 7, 7);
            _waterStreakTexture = CreateSoftGlowTexture(GameStates.Global.Device, 14, 5);
            Destroy+=(_,_)=>{_spiritMoteTexture?.Dispose();_spiritMoteTexture=null;_waterStreakTexture?.Dispose();_waterStreakTexture=null;foreach(var texture in _textures.Values)texture.Dispose();_textures.Clear();};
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
        private rect GetAtlasCellBounds(string itemId)
        {
            if (_atlasCellBounds.TryGetValue(itemId, out rect cached))
            {
                return cached;
            }
            Texture2D atlas = GetTexture(DawnItemIcons.AtlasPath);
            (int column, int row, int topOverride, int bottomOverride) = itemId switch
            {
                "dawn.crude_tool" => (2, 1, 418, 815),
                "dawn.stone_blade" => (0, 2, -1, -1),
                "dawn.copper_blade" => (1, 2, -1, -1),
                _ => (0, 0, -1, -1)
            };
            int left = atlas.Width * column / 3;
            int right = atlas.Width * (column + 1) / 3;
            int top = topOverride >= 0 ? topOverride : atlas.Height * row / 3;
            int bottom = bottomOverride >= 0 ? bottomOverride : atlas.Height * (row + 1) / 3;
            col[] pixels = new col[atlas.Width * atlas.Height];
            atlas.GetData(pixels);
            int minX = right;
            int minY = bottom;
            int maxX = -1;
            int maxY = -1;
            for (int y = top; y < bottom; y++)
            {
                for (int x = left; x < right; x++)
                {
                    if (pixels[(y * atlas.Width) + x].A > 0)
                    {
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x);
                        maxY = Math.Max(maxY, y);
                    }
                }
            }
            rect bounds = maxX >= minX
                ? new rect(minX, minY, maxX - minX + 1, maxY - minY + 1)
                : new rect(left, top, right - left, bottom - top);
            _atlasCellBounds[itemId] = bounds;
            return bounds;
        }
        private void Prop(string id,string texture,double x,double y,float width,float height,rect? source=null,bool preserveAspect=false,float rotationDeg=0f,float zOffset=-.1f,vec2? uvAnchor=null)
        {
            if(!_props.TryGetValue(id,out var entity))
            {entity=SceneData.World.DataBuffers.Entities.Create<IEntityData>(_template,new((float)x,(float)y));_props.Add(id,entity);}
            var data=entity.Data;data.Location=new((float)x,(float)y);
            data.RotationDeg=rotationDeg;
            var tex=GetTexture(texture);data.UIData.UITexture=tex;
            var bounds=source??_opaqueBounds[texture];
            data.UIData.UICoordSourceXY=bounds;
            if(preserveAspect)
            {
                var fit=DawnArtProjection.Fit(width,height,bounds.Width,bounds.Height);
                width=fit.X;height=fit.Y;
            }
            data.UIData.UISize=new(width,height);data.UIData.UVAnchor=uvAnchor??new vec2(.5f,1f);
            data.UIData.ZOffset=zOffset;data.UIData.ZMode=ZMode.Vertical;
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
                // In particular the west tree at (-26.5,-11) used to cover the
                // talisman and approaching player. These are art-only clearings.
                if(DawnScenery.OverlapsPoint(scenery,-23,-12,1.6)||DawnScenery.OverlapsPoint(scenery,-26,-12,1.6))continue;
                if(session._save.ResourceNodes.Values.Any(n=>DawnScenery.OverlapsPoint(scenery,n.X,n.Y)))continue;
                if(session._sim.State.Devices.Values.Any(d=>DawnScenery.OverlapsFootprint(scenery,d.X,d.Y,session._catalog.Devices[d.TypeId].Width,session._catalog.Devices[d.TypeId].Height)))continue;
                Prop(scenery.Id,scenery.Texture,scenery.X,scenery.Y,scenery.Width,scenery.Height);
            }
            foreach(var node in session._save.ResourceNodes.Values)
            {
                if(node.Remaining<=0)continue;
                string tex=node.ItemId switch
                {
                    "dawn.wood"=>"Textures/over_oak_tree.png",
                    "dawn.stone"=>"Textures/item_gravel.png",
                    "dawn.copper_ore"=>"Demo/Dawn/Art/copper-ore-v1.png",
                    "dawn.herb"=>"Textures/over_flower_blue.png",
                    "dawn.spirit_crystal"=>"Demo/Dawn/Art/spirit-crystal-v1.png",
                    _=>"Textures/over_flower_red.png"
                };
                if(node.ItemId=="dawn.stone")
                    // A recognizable pile, cropped to opaque pixels; keep its foot and gather target unchanged.
                    Prop(node.Id,tex,node.X,node.Y,1.2f,.8f,new rect(2,7,28,18),preserveAspect:true);
                else
                    Prop(node.Id,tex,node.X,node.Y,node.ItemId=="dawn.wood"?2:1,node.ItemId=="dawn.wood"?3:1);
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
            if(session.EquippedToolOrWeaponId() is string equipmentId)
            {
                rect equipmentSource = GetAtlasCellBounds(equipmentId);
                vec2 facing = session.FacingDirection;
                bool isTool = equipmentId == "dawn.crude_tool";
                vec2 centerAnchor = new vec2(.5f, .5f);
                if(session.IsUsingHeldToolOrWeapon && !session._flying)
                {
                    float baseAngle = MathF.Atan2(facing.Y, facing.X);
                    float swingAngle;
                    float reach;
                    if(session.AttackVisualRemaining > 0f)
                    {
                        float progress = 1f - (session.AttackVisualRemaining / .18f);
                        swingAngle = baseAngle - .9f + (progress * 1.8f);
                        reach = .62f;
                    }
                    else
                    {
                        float chopWave = MathF.Sin((float)session.GatherProgress * 16f) * .65f;
                        swingAngle = baseAngle + chopWave;
                        reach = .52f;
                    }
                    vec2 handPos = session.Position + new vec2(MathF.Cos(swingAngle) * reach, (MathF.Sin(swingAngle) * reach) - .78f);
                    float swingDeg = swingAngle * (180f / MathF.PI);
                    float rotationDeg = swingDeg + (isTool ? 135f : 45f);
                    float zOffset = MathF.Sin(swingAngle) >= -.15f ? 1.16f : -.20f;
                    Prop("equipment.held", DawnItemIcons.AtlasPath, handPos.X, handPos.Y, .45f, .45f,
                        source: equipmentSource, preserveAspect: true, rotationDeg: rotationDeg, zOffset: zOffset, uvAnchor: centerAnchor);
                }
                else
                {
                    float side = facing.X < -.1f ? .23f : -.23f;
                    float holsterAngle = isTool ? -90f : 180f;
                    float zOffset = facing.Y < -.35f ? -.20f : 1.12f;
                    Prop("equipment.held", DawnItemIcons.AtlasPath, session.Position.X + side, session.Position.Y - .85f, .33f, .33f,
                        source: equipmentSource, preserveAspect: true, rotationDeg: holsterAngle, zOffset: zOffset, uvAnchor: centerAnchor);
                }
            }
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
            DrawSpringWaterFlow(args);
            DrawSpringSpiritMotes(args);
        }
        private void DrawSpringWaterFlow(IFrameEventArgs args)
        {
            if (_waterStreakTexture is null || _spiritMoteTexture is null)
            {
                return;
            }

            const float poolCenterX = 11.0f;
            const float poolCenterY = -8.40f;
            const float poolRx = 0.92f;
            const float poolRy = 0.68f;
            const float spoutX = 11.0f;
            const float spoutTopY = -9.32f;

            float timeSeconds = args.SceneTime * 0.016f;
            AuraEngine.Framework.Render.AuraSpriteBatch spriteBatch = GameStates.Global.SpriteBatch;
            rect streakSource = new rect(0, 0, _waterStreakTexture.Width, _waterStreakTexture.Height);
            rect moteSource = new rect(0, 0, _spiritMoteTexture.Width, _spiritMoteTexture.Height);

            // 1. Bright aqua water-column ribbons pouring down from the upper spout into the pool
            const int spoutRibbonCount = 4;
            for (int i = 0; i < spoutRibbonCount; i++)
            {
                float seed = Hash01((i * 23) + 7);
                float t = ((timeSeconds * 1.45f) + (i / (float)spoutRibbonCount)) % 1f;
                float fade = MathF.Sin(MathF.PI * t);
                float y = spoutTopY + (t * 0.36f);
                float xOffset = MathF.Sin((timeSeconds * 3.2f) + (i * 1.9f)) * 0.025f;
                float width = 0.14f + (t * 0.10f);
                float height = 0.18f + (seed * 0.06f);
                col ribbonColor = LuminousTint(175, 244, 255, 85, 0.55f * fade);
                spriteBatch.Draw(
                    _spiritMoteTexture,
                    new rect(spoutX + xOffset - (width * 0.5f), y - (height * 0.5f), width, height),
                    moteSource,
                    ribbonColor,
                    0.0f,
                    vec2.Zero,
                    vec2.One,
                    SpriteEffects.None,
                    0.96f);
            }

            // 2. Soft translucent light-blue/cyan-white water wave highlight streaks flowing from spout toward lower/outer pool
            const int streakCount = 11;
            for (int i = 0; i < streakCount; i++)
            {
                float seedA = Hash01((i * 17) + 3);
                float seedB = Hash01((i * 31) + 11);
                float seedC = Hash01((i * 43) + 19);

                float cycle = 2.6f + (seedA * 1.4f);
                float t = ((timeSeconds / cycle) + seedB) % 1f;
                float fade = MathF.Sin(MathF.PI * t);

                // Flow from upper-center spout fan outward and downward across the blue water surface
                float fanAngle = (seedC - 0.5f) * 2.15f;
                float reach = 0.14f + (t * 0.78f);
                float nx = MathF.Sin(fanAngle) * reach * 0.88f;
                float ny = -0.78f + (MathF.Cos(fanAngle * 0.6f) * reach * 1.62f);

                // Clamp strictly inside pool water ellipse
                float normSq = (nx * nx) + (ny * ny);
                if (normSq > 0.82f)
                {
                    float scale = MathF.Sqrt(0.82f / normSq);
                    nx *= scale;
                    ny *= scale;
                }

                float sway = MathF.Sin((timeSeconds * 2.2f) + (i * 1.4f)) * 0.03f;
                float wx = poolCenterX + (nx * poolRx) + sway;
                float wy = poolCenterY + (ny * poolRy);

                float shimmer = 0.65f + (0.35f * MathF.Sin((timeSeconds * 3.4f) + (i * 2.1f)));
                float intensity = fade * shimmer * (0.42f + (seedA * 0.22f));
                if (intensity <= 0.01f)
                {
                    continue;
                }

                float streakW = 0.28f + (t * 0.26f) + (seedB * 0.10f);
                float streakH = 0.08f + (seedA * 0.04f);
                col streakColor = i % 2 == 0
                    ? LuminousTint(175, 242, 255, 78, intensity)
                    : LuminousTint(135, 224, 252, 68, intensity);

                spriteBatch.Draw(
                    _waterStreakTexture,
                    new rect(wx - (streakW * 0.5f), wy - (streakH * 0.5f), streakW, streakH),
                    streakSource,
                    streakColor,
                    0.0f,
                    vec2.Zero,
                    vec2.One,
                    SpriteEffects.None,
                    0.96f);
            }

            // 3. Soft shimmering water glints inside the pool water contour
            const int glintCount = 12;
            for (int i = 0; i < glintCount; i++)
            {
                float seedA = Hash01((i * 29) + 5);
                float seedB = Hash01((i * 41) + 13);
                float seedC = Hash01((i * 59) + 23);

                float cycle = 2.2f + (seedA * 1.6f);
                float t = ((timeSeconds / cycle) + seedB) % 1f;
                float fade = MathF.Sin(MathF.PI * t);
                float twinkle = 0.35f + (0.65f * (0.5f + (0.5f * MathF.Sin((timeSeconds * (4.0f + (seedA * 2.5f))) + (i * 2.3f)))));
                float intensity = fade * twinkle * 0.68f;
                if (intensity <= 0.01f)
                {
                    continue;
                }

                float angle = (seedC * MathF.PI * 2f) + (MathF.Sin((timeSeconds * 0.8f) + i) * 0.15f);
                float radial = 0.16f + (t * 0.68f);
                float gx = poolCenterX + (MathF.Cos(angle) * poolRx * radial);
                float gy = poolCenterY + (MathF.Sin(angle) * poolRy * radial);

                float size = 0.07f + (seedB * 0.05f);
                col glintColor = LuminousTint(210, 252, 255, 80, intensity);
                spriteBatch.Draw(
                    _spiritMoteTexture,
                    new rect(gx - (size * 0.5f), gy - (size * 0.5f), size, size),
                    moteSource,
                    glintColor,
                    0.0f,
                    vec2.Zero,
                    vec2.One,
                    SpriteEffects.None,
                    0.955f);
            }
        }
        private void DrawSpringSpiritMotes(IFrameEventArgs args)
        {
            if (_spiritMoteTexture is null)
            {
                return;
            }

            float timeSeconds = args.SceneTime * 0.016f;
            AuraEngine.Framework.Render.AuraSpriteBatch spriteBatch = GameStates.Global.SpriteBatch;
            rect sourceRect = new rect(0, 0, _spiritMoteTexture.Width, _spiritMoteTexture.Height);

            // Subtle rising cyan-white spirit motes centered on the actual spring pool (11, -8.40)
            DrawMoteCluster(spriteBatch, sourceRect, 11.0f, -8.40f, 1.55f, 14, 100, timeSeconds);

            // Subtle rising cyan-white spirit motes around each built spirit collector
            int collectorIndex = 0;
            foreach (Simulation.DawnDeviceState device in session._sim.State.Devices.Values)
            {
                if (device.TypeId != "dawn.device.spirit_collector")
                {
                    continue;
                }
                Simulation.DawnDeviceDefinition type = session._catalog.Devices[device.TypeId];
                float cx = (float)(device.X + (type.Width * 0.5));
                float cy = (float)(device.Y + (type.Height * 0.5));
                DrawMoteCluster(spriteBatch, sourceRect, cx, cy, 1.05f, 6, 300 + (collectorIndex * 37), timeSeconds);
                collectorIndex++;
            }
        }
        private void DrawMoteCluster(
            AuraEngine.Framework.Render.AuraSpriteBatch spriteBatch,
            rect sourceRect,
            float centerX,
            float centerY,
            float maxRadius,
            int moteCount,
            int seedOffset,
            float timeSeconds)
        {
            for (int i = 0; i < moteCount; i++)
            {
                int seedBase = seedOffset + i;
                float seedA = Hash01((seedBase * 19) + 5);
                float seedB = Hash01((seedBase * 37) + 13);
                float seedC = Hash01((seedBase * 53) + 23);
                float seedD = Hash01((seedBase * 71) + 31);

                float cycle = 3.8f + (seedA * 2.2f);
                float life = ((timeSeconds / cycle) + seedB) % 1f;
                float fade = MathF.Sin(MathF.PI * life);
                float intensity = fade * (0.42f + (seedC * 0.24f));
                if (intensity <= 0.01f)
                {
                    continue;
                }

                float radial = maxRadius * MathF.Pow(seedC, 0.85f);
                float angle = seedD * MathF.PI * 2f;
                float baseX = centerX + (MathF.Cos(angle) * radial);
                float baseY = centerY + (MathF.Sin(angle) * radial * 0.78f);

                float sway = MathF.Sin((timeSeconds * (1.1f + (seedA * 0.8f))) + (seedBase * 1.7f)) * (0.10f + (seedD * 0.08f));
                float rise = life * (0.85f + (seedB * 0.55f));
                float mx = baseX + sway;
                float my = baseY - rise;

                float size = 0.09f + (seedA * 0.07f);
                col color = i % 2 == 0
                    ? LuminousTint(185, 248, 255, 68, intensity)
                    : LuminousTint(145, 232, 255, 62, intensity);

                spriteBatch.Draw(
                    _spiritMoteTexture!,
                    new rect(mx - (size * 0.5f), my - (size * 0.5f), size, size),
                    sourceRect,
                    color,
                    0.0f,
                    vec2.Zero,
                    vec2.One,
                    SpriteEffects.None,
                    0.95f);
            }
        }
        private static Texture2D CreateSoftGlowTexture(GraphicsDevice device, int width, int height)
        {
            Texture2D texture = new Texture2D(device, width, height);
            col[] pixels = new col[width * height];
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;
            float rx = MathF.Max(1f, cx);
            float ry = MathF.Max(1f, cy);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float dist = MathF.Sqrt((dx * dx) + (dy * dy));
                    float a = Math.Clamp(1f - dist, 0f, 1f);
                    a *= a;
                    byte v = (byte)Math.Clamp((int)MathF.Round(255f * a), 0, 255);
                    pixels[(y * width) + x] = new col(v, v, v, v);
                }
            }
            texture.SetData(pixels);
            return texture;
        }
        private static float Hash01(int seed)
        {
            uint x = (uint)seed;
            x ^= x >> 16;
            x *= 0x7feb352dU;
            x ^= x >> 15;
            x *= 0x846ca68bU;
            x ^= x >> 16;
            return (x & 0x00FFFFFFU) / 16777216f;
        }
        private static col LuminousTint(byte r, byte g, byte b, byte alpha, float intensity)
        {
            float clamped = Math.Clamp(intensity, 0f, 1f);
            return new col(
                (byte)Math.Clamp((int)MathF.Round(r * clamped), 0, 255),
                (byte)Math.Clamp((int)MathF.Round(g * clamped), 0, 255),
                (byte)Math.Clamp((int)MathF.Round(b * clamped), 0, 255),
                (byte)Math.Clamp((int)MathF.Round(alpha * clamped), 0, 255));
        }
    }
}
