using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private readonly DawnCanvas _skyCanvas=new();
    public void DrawGround(IFrameEventArgs args)=>_groundArt.DrawGround(args);
    private static readonly vec2[] CliffEdges=CreateCliffEdges();
    private static vec2[] CreateCliffEdges()
    {
        var edges=new List<vec2>();
        foreach(var island in new[]{(X:0f,Rx:35f,Ry:25f),(X:67f,Rx:12f,Ry:10f),(X:150f,Rx:16f,Ry:12f)})
        {
            int count=(int)(MathF.PI*(island.Rx+island.Ry)/2);
            for(int i=0;i<count;i++){float angle=i*MathF.Tau/count;edges.Add(new(island.X+MathF.Cos(angle)*island.Rx,MathF.Sin(angle)*island.Ry));}
        }
        return edges.OrderBy(p=>p.Y).ToArray();
    }
    public void DrawSkyBackground(float sceneTime)
    {
        _skyCanvas.Begin();
        _skyCanvas.Box(-1000,-1000,3280,2720,new col(102,166,178));
        _skyCanvas.Picture("Demo/Dawn/Art/sky-v1.png",-20-MathF.Sin(sceneTime*.0008f)*8,-18,1320,756);
        // Island sides sit behind the transparent World surface; terrain hides the turf lip.
        // These are visual props only. Ground/collision/save coordinates stay unchanged.
        foreach(vec2 edge in CliffEdges)
        {
            vec2 screen=edge*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
            vec2 point=(screen-_skyCanvas.Offset)/_skyCanvas.Scale;
            float tile=SceneData.Camera.Scale/_skyCanvas.Scale,width=4.8f*tile,height=6.1f*tile;
            if(point.X+width*.5f<0||point.X-width*.5f>1280||point.Y+height<0||point.Y-height*.14f>720)continue;
            _skyCanvas.Picture("Demo/Dawn/Art/cliff-v1.png",point.X-width*.5f,point.Y-height*.14f,width,height);
        }
    }

    private void DrawCombatAndTravel()
    {
        foreach(var enemy in _save.EnemyStates.Values)
        {
            if(enemy.Defeated||!_brains.TryGetValue(enemy.Id,out var brain))continue;
            if(brain.Phase is "windup" or "charge")
            {
                bool charging=brain.Phase=="charge";
                for(float distance=0;distance<4.8f;distance+=.22f)
                {
                    var point=Project(enemy.X+brain.Direction.X*distance,enemy.Y+brain.Direction.Y*distance);
                    _canvas.Box(point.X-3,point.Y-3,6,6,charging?new col(224,99,64,210):new col(238,185,81,150),.046f);
                }
            }
        }
        if(_attackVisual>0)
        {
            float angle=MathF.Atan2(_facing.Y,_facing.X),progress=1-_attackVisual/.18f;
            for(int i=0;i<13;i++)
            {
                float arc=angle-.9f+progress*1.8f-i*.045f;
                vec2 point=Project(Position.X+MathF.Cos(arc)*1.1,Position.Y+MathF.Sin(arc)*1.1-.45);
                _canvas.Box(point.X-3,point.Y-3,6,6,new col(242,225,168,220-i*12),.045f);
            }
        }
        if(HasMouseMove)
        {
            var target=_mousePath[^1];vec2 point=Project(target.X,target.Y);
            for(int i=0;i<16;i++)
            {
                float angle=i*MathF.PI/8;_canvas.Box(point.X+MathF.Cos(angle)*9-1,point.Y+MathF.Sin(angle)*5-1,3,3,DawnCanvas.Jade,.045f);
            }
        }
        if(_flying)
        {
            // UpdateFlight tests progress 0.40..0.55 and |lane| < 0.7 on the current
            // origin/target segment, including return and abort flights.
            for(int row=-2;row<=2;row++)for(int i=0;i<8;i++)
            {
                double progress=.4+.15*i/7.0;
                vec2 centre=vec2.Lerp(_flightOrigin,_flightTarget,(float)progress);
                double y=centre.Y+row*.35*Math.Sin(progress*Math.PI);
                vec2 point=Project(centre.X,y);_canvas.Box(point.X-7,point.Y-2,14,4,new col(224,239,215,210),.045f);
            }
        }
    }
}
