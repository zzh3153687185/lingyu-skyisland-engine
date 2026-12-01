using AuraEngine.Framework;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private void DrawStoryDialogue()
    {
        string key=_dialogue[_dialogueIndex];
        string body=DawnText.Get(key);
        int separator=body.IndexOf('：');
        int firstBreak=body.IndexOf('\n');
        bool named=separator>0&&separator<9&&(firstBreak<0||separator<firstBreak);
        string speaker=named?body[..separator]:DawnText.Get("ExhibitNarration");
        if(named)body=body[(separator+1)..];
        bool elder=speaker=="岚伯";
        bool ridge=IsFirstRidgeArrivalPrompt();

        _canvas.HitArea(0,0,1280,720,()=>{});
        _canvas.Box(0,0,1280,720,new col(4,13,18,125),.025f);
        float panelY=ridge?395:450;
        if(elder)
        {
            var portrait=_canvas.Texture("Demo/Dawn/Art/elder-portrait-v1.png");
            float height=410,width=height*portrait.Width/portrait.Height;
            _canvas.Picture(portrait,102,panelY-height+25,width,height,depth:.023f);
        }
        _canvas.Skin("panel",100,panelY,1080,684-panelY,.022f);
        _canvas.Box(100,panelY,1080,3,DawnCanvas.Jade,.020f);
        _canvas.Box(126,panelY-31,190,37,new col(25,54,53,255),.018f);
        _canvas.Box(126,panelY-31,190,2,DawnCanvas.Amber,.015f);
        _canvas.Text(speaker,142,panelY-22,1.3f,DawnCanvas.Amber,.010f);
        _canvas.Text(DawnText.Format("ExhibitStoryPage",_dialogueIndex+1,_dialogue.Length),1096,panelY+17,1,DawnCanvas.Muted,.010f);
        UiTextBlock(body,134,panelY+22,930,1.3f,DawnCanvas.Ink,ridge?5:6,.010f);
        if(ridge)
        {
            bool targetAvailable=RidgeArrivalGuardian() is not null;
            UiTextBlock(DawnText.Get(targetAvailable?"RidgeEngageHelp":"RidgeEngageUnavailable"),134,568,1012,1,DawnCanvas.Muted,2,.010f);
            UiButton(DawnText.Get("RidgeEngageButton"),134,630,440,EngageRidgeArrivalGuardian,targetAvailable);
        }
        UiButton(DawnText.Get("NextDialogue"),830,630,320,AdvanceDialogue);
    }

    private void DrawWorldObjectiveAndGather(DawnHudVisibility hud)
    {
        if(!_save.BookAcquired)
        {
            vec2 target=Project(-18,-12);
            double distance=Distance(-18,-12,Position);
            DrawObjectiveMarker(target,distance,true,hud);
        }
        else if(!_sim.State.CompletedQuests.Contains("dawn.quest.tools")&&
                _sim.EventCount("discovered","dawn.homestead")==0)
        {
            DrawObjectiveMarker(Project(0,0),Distance(0,0,Position),false,hud);
        }

        if(_gatherNode is null||_gatherProgress<=0||
            !_save.ResourceNodes.TryGetValue(_gatherNode,out var resource))return;
        vec2 point=Project(resource.X,resource.Y);
        string name=DawnText.Format("ExhibitGather",_catalog.Items[resource.ItemId].Name);
        float width=MathF.Max(124,UiTextWidth(name)+20);
        float x=point.X-width*.5f,y=point.Y-80;
        if(!DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,40))return;
        _canvas.Box(x,y,width,38,new col(13,29,33,245),.043f);
        _canvas.Text(name,x+8,y+4,1,DawnCanvas.Ink,.041f);
        _canvas.Box(x+8,y+28,width-16,4,new col(62,81,74),.040f);
        float progress=Math.Clamp((float)(_gatherProgress/_gatherDuration),0,1);
        if(progress>0)_canvas.Box(x+8,y+28,(width-16)*progress,4,DawnCanvas.Jade,.039f);
    }

    private void DrawObjectiveMarker(vec2 point,double distance,bool book,DawnHudVisibility hud)
    {
        bool near=book&&distance<2;
        vec2 direction=point-new vec2(640,360);
        float ax=MathF.Abs(direction.X),ay=MathF.Abs(direction.Y);
        string arrow=ax>ay*2 ? (direction.X<0?"←":"→") :
            ay>ax*2 ? (direction.Y<0?"↑":"↓") :
            direction.X<0 ? (direction.Y<0?"↖":"↙") : (direction.Y<0?"↗":"↘");
        string label=near?DawnText.Get("ExhibitBookInteract"):
            DawnText.Format(book?"ExhibitBookDistance":"ExhibitHomeDistance",arrow,distance);
        float width=UiTextWidth(label,1.12f)+32;
        float x=point.X-width*.5f,y=point.Y-104;
        if(!DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,36))
        {
            x=Math.Clamp(point.X-width*.5f,360,890-width);
            y=Math.Clamp(point.Y-100,253,465);
            if(!DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,36))return;
        }
        _canvas.Box(x,y,width,31,new col(16,35,39,248),.043f);
        _canvas.Box(x,y,3,31,DawnCanvas.Amber,.042f);
        _canvas.Text(label,x+12,y+6,1.12f,near?DawnCanvas.Jade:DawnCanvas.Amber,.040f);
    }
}

