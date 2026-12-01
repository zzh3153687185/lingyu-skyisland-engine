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
        bool bookPage=key=="DialogueBookTaken";
        float panelX=elder?300:100, panelY=ridge?390:444;
        float panelWidth=1180-panelX;
        _canvas.Skin(bookPage?"book_page":named?"dialog":"narration",panelX,panelY,panelWidth,684-panelY,.022f);
        if(elder)
        {
            var portrait=_canvas.Texture("Demo/Dawn/Art/elder-portrait-v1.png");
            float height=460,width=height*portrait.Width/portrait.Height;
            _canvas.Picture(portrait,35,684-height,width,height,depth:.021f);
        }
        float textX=elder?415:136;
        _canvas.Skin("nameplate",textX,panelY-27,196,38,.018f);
        _canvas.Text(speaker,textX+15,panelY-17,1.3f,new col(45,38,24),.010f);
        col ink=bookPage?new col(49,56,47):DawnCanvas.Ink;
        _canvas.Text(DawnText.Format("ExhibitStoryPage",_dialogueIndex+1,_dialogue.Length),1096,panelY+15,1,bookPage?ink:DawnCanvas.Muted,.010f);
        // The source text is authoritative. Separate the last instruction paragraph visually,
        // without replacing or reordering it.
        int instruction=body.LastIndexOf("\n\n",StringComparison.Ordinal);
        string narrative=instruction>=0?body[..instruction]:body;
        string guidance=instruction>=0?body[(instruction+2)..]:"";
        float textWidth=1128-textX;
        UiTextBlock(narrative,textX,panelY+31,textWidth,1.3f,ink,4,.010f);
        if(guidance.Length>0)
        {
            _canvas.Box(textX,panelY+(ridge?108:127),textWidth,1,bookPage?new col(112,93,57):DawnCanvas.Jade,.015f);
            _canvas.Picture("Demo/Dawn/Art/UI/objective_arrows_8.png",textX,panelY+(ridge?119:138),18,18,depth:.010f,source:new rect(16,0,16,16));
            UiTextBlock(guidance,textX+28,panelY+(ridge?117:136),textWidth-28,1,bookPage?ink:DawnCanvas.Amber,2,.010f);
        }
        if(ridge)
        {
            bool targetAvailable=RidgeArrivalGuardian() is not null;
            UiTextBlock(DawnText.Get(targetAvailable?"RidgeEngageHelp":"RidgeEngageUnavailable"),134,568,1012,1,DawnCanvas.Muted,2,.010f);
            UiButton(DawnText.Get("RidgeEngageButton"),134,630,440,EngageRidgeArrivalGuardian,targetAvailable);
        }
        UiButton(DawnText.Get("NextDialogue"),830,630,320,AdvanceDialogue);
    }

    private double _gatherConfirmTime;
    private vec2 _gatherConfirmPoint;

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

        // A short world-space visual plays only after inventory was actually credited.
        if(_gatherConfirmTime>0)
        {
            vec2 confirmation=Project(_gatherConfirmPoint.X,_gatherConfirmPoint.Y);
            float cx=confirmation.X-22,cy=confirmation.Y-48;
            int frame=_reduceLocatorMotion?2:Math.Clamp((int)((.48-_gatherConfirmTime)/.12),0,3);
            if(DawnHudLayout.DeviceLabelAvoidsHud(cx,cy,44,hud,44))
                _canvas.Picture("Demo/Dawn/Art/UI/confirm_burst_4f.png",cx,cy,44,44,depth:.038f,
                    source:new rect(frame*32,0,32,32));
        }

        if(_gatherNode is null||_gatherProgress<=0||
            !_save.ResourceNodes.TryGetValue(_gatherNode,out var resource))return;
        vec2 point=Project(resource.X,resource.Y);
        string name=DawnText.Format("ExhibitGather",_catalog.Items[resource.ItemId].Name);
        float width=MathF.Max(124,UiTextWidth(name)+20);
        float x=point.X-width*.5f,y=point.Y-80;
        if(!DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,40))return;
        _canvas.Skin("panel",x,y,width,38,.043f);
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
        int arrow=ax>ay*2 ? (direction.X<0?0:1) :
            ay>ax*2 ? (direction.Y<0?2:3) :
            direction.X<0 ? (direction.Y<0?4:5) : (direction.Y<0?6:7);
        string label=near?DawnText.Get("ExhibitBookInteract"):
            DawnText.Format(book?"ExhibitBookDistance":"ExhibitHomeDistance","",distance).TrimStart();
        float width=UiTextWidth(label,1.12f)+44;
        float x=point.X-width*.5f,y=point.Y-104;
        bool anchored=DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,64);
        if(!anchored)
        {
            x=Math.Clamp(point.X-width*.5f,360,890-width);
            y=Math.Clamp(point.Y-100,253,465);
            if(!DawnHudLayout.DeviceLabelAvoidsHud(x,y,width,hud,64))return;
        }
        _canvas.Skin("panel",x,y,width,31,.043f);
        if(near)_canvas.Picture("Demo/Dawn/Art/UI/icon_pin.png",x+7,y+5,22,22,depth:.041f);
        else _canvas.Picture("Demo/Dawn/Art/UI/objective_arrows_8.png",x+9,y+7,18,18,depth:.041f,source:new rect(arrow*16,0,16,16));
        _canvas.Text(label,x+34,y+6,1.12f,near?DawnCanvas.Jade:DawnCanvas.Amber,.040f);
        // The pin sits below its label only if the complete footprint clears the HUD.
        if(anchored)_canvas.Picture("Demo/Dawn/Art/UI/objective_marker"+(near?"_near":"")+".png",x+width*.5f-12,y+31,24,32,depth:.043f);
    }
}

