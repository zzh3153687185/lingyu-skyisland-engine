using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private vec2 Project(double x,double y)
    {
        vec2 screen=new vec2((float)x,(float)y)*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
        return(screen-_canvas.Offset)/_canvas.Scale;
    }
    public override void Draw(IFrameEventArgs args)
    {
        _canvas.Begin();
        DrawWorldMarkers();
        _canvas.Box(18,18,330,90,new col(12,28,32,235));
        _canvas.Text(DawnText.Get("Title"),32,28,1.4f,DawnCanvas.Jade);
        _canvas.Text(DawnText.Format("Health",Math.Ceiling(_save.PlayerHP)),32,59);
        _canvas.Box(32,86,280,6,new col(55,51,48));_canvas.Box(32,86,(float)_save.PlayerHP*2.8f,6,new col(192,104,88));
        var pool=_sim.State.EnergyPools.GetValueOrDefault(DawnMap.Area(Position.X));
        _canvas.Box(18,120,330,76,new col(12,28,32,235));
        _canvas.Text(DawnText.Format("Energy",pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0),32,132,.9f);
        _canvas.Text(DawnText.Format("Battery",_sim.State.BatteryEnergy),32,162,.9f,DawnCanvas.Jade);
        var quest=_catalog.Quests.Values.FirstOrDefault(q=>!_sim.State.CompletedQuests.Contains(q.Id));
        _canvas.Box(900,18,362,105,new col(12,28,32,235));
        _canvas.Text(quest?.Name??DawnText.Get("ChapterComplete"),918,32,1.1f,DawnCanvas.Amber);
        if(quest is not null)_canvas.Text(DawnText.Get("Hint_"+quest.Id.Split('.').Last()),918,65,.9f);
        _canvas.Text(DawnText.Get("ControlsFooter"),20,684,.9f,DawnCanvas.Muted);
        if(_save.RunKind=="developer")_canvas.Text(DawnText.Format("DeveloperBadge",_save.CheckpointId),470,20,.9f,DawnCanvas.Amber);
        if(_linkingMode)_canvas.Text(DawnText.Get("LinkDragHint"),400,640,1,DawnCanvas.Amber);
        if(_placingType is not null)_canvas.Text(DawnText.Get("PlacementHint"),400,640,1,DawnCanvas.Amber);
        if(_toastTime>0){_canvas.Box(330,595,620,46,new col(15,29,33,240),.02f);_canvas.Text(_toast,345,608,.95f,DawnCanvas.Amber,.01f);}
        if(_flying){_canvas.Text(DawnText.Format("FlightProgress",Math.Round(_flightProgress*100)),455,120,1.2f,DawnCanvas.Jade);}
        if(_overlay.Length==0)return;
        _canvas.Box(0,0,1280,720,new col(4,13,18,185),.025f);
        _canvas.Box(190,76,900,565,new col(17,34,39,250),.022f);
        _canvas.Box(190,76,900,3,DawnCanvas.Jade,.020f);
        _canvas.Text(DawnText.Get("Panel_"+_overlay),216,98,1.5f,DawnCanvas.Jade,.015f);
        if(_overlay is not "dialogue" and not "dead")_canvas.Button(DawnText.Get("Close"),940,94,120,()=>SetOverlay(""));
        switch(_overlay)
        {
            case "inventory":DrawInventory();break;
            case "craft":DrawCrafting();break;
            case "book":DrawBook();break;
            case "device":DrawDevice();break;
            case "links":
                _canvas.Text(DawnText.Get("LogisticsHelp"),220,170,1.1f);
                _canvas.Button(DawnText.Get("BeginLinking"),220,420,300,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
                int ly=480;foreach(var link in _sim.State.Links.Values.Take(2))
                {_canvas.Text(DawnText.Format("LinkBuffer",_catalog.Items[link.ItemId].Name,link.Buffer.Amount),220,ly);string id=link.Id;_canvas.Button(DawnText.Get("TakeBuffer"),650,ly-8,150,()=>Result(_sim.TryTakeLinkBuffer(id)));_canvas.Button(DawnText.Get("Remove"),820,ly-8,150,()=>Result(_sim.TryDismantleLink(id)));ly+=52;}break;
            case "dialogue":
                _canvas.Text(DawnText.Get(_dialogue[_dialogueIndex]),225,200,1.2f);
                _canvas.Button(DawnText.Get("NextDialogue"),710,540,320,AdvanceDialogue);break;
            case "pause":
                _canvas.Text(DawnText.Get("PauseDescription"),220,180,1.1f);
                _canvas.Button(DawnText.Get("Resume"),220,300,340,()=>SetOverlay(""));
                _canvas.Button(DawnText.Get("Save"),220,355,340,()=>{Save();Toast(DawnText.Get("Saved"));});
                _canvas.Button(DawnText.Get("BackToTitle"),220,410,340,()=>{Save();SceneData.World.Dispose();DawnModule.Current=null;GameStates.ChangeScene(new DawnTitleScene());});break;
            case "flight":
                _canvas.Text(DawnText.Get("FlightHelp"),220,180,1.1f);
                _canvas.Button(DawnText.Get("Takeoff"),220,430,340,StartFlight);break;
            case "flight_abort":
                _canvas.Text(DawnText.Get("FlightAbortHelp"),220,180,1.1f);
                _canvas.Button(DawnText.Get("ReturnFlight"),220,390,340,()=>{_flightTarget=_flightOrigin;_flightOrigin=Position;_flightProgress=0;_flightReturning=true;SetOverlay("");});break;
            case "portal":
                _canvas.Text(DawnText.Get("PortalHelp"),220,180,1.1f);
                _canvas.Button(DawnText.Get("CrossPortal"),220,420,400,CrossPortal,_sim.Inventory.Count("dawn.ancient_talisman")>0&&!_save.TalismanConsumed);break;
            case "dead":
                _canvas.Text(DawnText.Get("DeathHelp"),220,180,1.1f);
                _canvas.Button(DawnText.Get("Awaken"),220,440,340,()=>SetOverlay(""));break;
            case "ending":
                _canvas.Text(DawnText.Get("EndingText"),220,170,1.2f);
                _canvas.Text(DawnText.Format("EndingStats",Math.Floor(_save.GameSeconds/60),_sim.State.XP,_sim.EventCount("automation","dawn.copper_plate")),220,350,1);
                _canvas.Button(DawnText.Get("KeepExploring"),220,480,340,()=>SetOverlay(""));
                _canvas.Button(DawnText.Get("ReturnHome"),630,480,340,()=>{SceneData.PlayerController.Entity.Data.Location=new(0,0);SetOverlay("");Save();});break;
            case "map":DrawMap();break;
            default:_canvas.Text(DawnText.Get("AllControls"),220,170,1.1f);break;
        }
    }
    private void DrawInventory()
    {
        var inventory=_sim.Inventory.Capture();
        for(int i=0;i<inventory.Slots.Count;i++)
        {
            int row=i/6,col=i%6;float x=218+col*138,y=160+row*92;
            var stack=inventory.Slots[i];_canvas.Box(x,y,128,82,new Color(29,51,52),.018f);
            if(stack is null)continue;
            _canvas.Text(_catalog.Items[stack.ItemId].Name,x+7,y+8,.82f,depth:.012f);
            _canvas.Text(stack.Amount.ToString(),x+7,y+32,.9f,DawnCanvas.Amber,.012f);
            var device=_catalog.Devices.Values.FirstOrDefault(d=>d.ItemId==stack.ItemId);
            if(device is not null)_canvas.Button(DawnText.Get("Place"),x+5,y+45,116,()=>{_placingType=device.Id;SetOverlay("");});
        }
        _canvas.Text(DawnText.Get("Keys")+string.Join(" / ",inventory.KeyItems.Keys.Select(k=>_catalog.Items[k].Name)),220,552,.95f,DawnCanvas.Jade,.01f);
        _canvas.Button(DawnText.Get("EatBerry"),220,588,280,()=>Eat("dawn.berry"));
    }
    private void DrawCrafting()
    {
        int i=0;
        foreach(var recipe in _catalog.Recipes.Values.Where(r=>r.Station=="hand"))
        {
            float x=220+(i%2)*420,y=153+(i/2)*80;i++;
            var r=recipe;_canvas.Button(r.Name,x,y,375,()=>Result(_sim.TryCraftHand(r.Id)));
            _canvas.Text(string.Join("  ",r.Inputs.Select(p=>_catalog.Items[p.Key].Name+" "+_sim.Inventory.Count(p.Key)+"/"+p.Value)),x,y+43,.76f,DawnCanvas.Muted,.012f);
        }
    }
    private void DrawBook()
    {
        _canvas.Text(DawnText.Format("ResearchPoints",_sim.State.TechPoints,_sim.State.XP),220,150,1.1f,DawnCanvas.Amber,.01f);
        int i=0;foreach(var technology in _catalog.Technologies.Values)
        {
            var t=technology;float x=220+(i%2)*420,y=200+(i/2)*91;i++;
            bool learned=_sim.State.UnlockedTech.Contains(t.Id);
            _canvas.Button(DawnText.Format(learned?"LearnedTech":"LearnTech",t.Name,t.Cost),x,y,380,()=>Result(_sim.TryResearch(t.Id)),!learned);
            _canvas.Text(DawnText.Get("Tech_"+t.Id.Split('.').Last()),x,y+45,.85f,DawnCanvas.Muted,.01f);
        }
    }
    private void DrawDevice()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var device)){SetOverlay("");return;}
        string id=device.Id;var type=_catalog.Devices[device.TypeId];
        _canvas.Text(DawnText.Format("DeviceStatus",type.Name,DawnText.Get("Status_"+device.Status),device.Durability,device.MaxDurability),220,151,1,DawnCanvas.Amber,.01f);
        _canvas.Text(DawnText.Format("DeviceActual",device.Last60SecondsOutput,device.Last60SecondsEnergy),220,178,.9f,DawnCanvas.Muted,.01f);
        int i=0;foreach(var recipe in _catalog.Recipes.Values.Where(r=>r.Station==device.TypeId))
        {string rid=recipe.Id;_canvas.Button(recipe.Name,220,214+(i++)*47,300,()=>Result(_sim.TrySetRecipe(id,rid)));}
        int iy=214;foreach(var input in device.Inputs)
        {
            string item=input.Key;long missing=_catalog.Recipes[device.RecipeId!].Inputs[item]-input.Value.Amount;
            _canvas.Button(DawnText.Format("Feed",_catalog.Items[item].Name,input.Value.Amount),555,iy,300,()=>Result(_sim.TryFeedDevice(id,item,missing)),missing>0);iy+=47;
        }
        if(device.TypeId=="dawn.device.chest")
        {
            int cy=214;foreach(var item in _catalog.Items.Values.Where(p=>!p.Critical).Take(7))
            {string iid=item.Id;_canvas.Button(DawnText.Format("ChestFilter",item.Name),555,cy,300,()=>Result(_sim.TrySetChestFilter(id,iid)));cy+=45;}
        }
        _canvas.Text(DawnText.Format("DeviceProgress",device.ProgressSeconds,device.Output.Amount,device.Continuous?DawnText.Get("Continuous"):device.RemainingBatches.ToString()),220,462,1,DawnCanvas.Ink,.01f);
        _canvas.Button(DawnText.Get("TakeOutput"),220,500,240,()=>Result(_sim.TryTakeOutput(id)));
        _canvas.Button(DawnText.Get("SetLimited"),490,500,240,()=>Result(_sim.TrySetProductionMode(id,false,1)));
        _canvas.Button(DawnText.Get("SetContinuous"),760,500,240,()=>Result(_sim.TrySetProductionMode(id,true)));
        _canvas.Button(DawnText.Get("Repair"),220,555,240,()=>Result(_sim.TryRepairDevice(id)));
        _canvas.Button(DawnText.Get("Dismantle"),490,555,240,()=>{var r=_sim.TryDismantleDevice(id);Result(r);if(r.Success)SetOverlay("");});
        _canvas.Button(DawnText.Get("BeginLinking"),760,555,240,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
    }
    private void DrawMap()
    {
        foreach(var anchor in State.DawnMapAnchors.All.Where(p=>!p.Key.StartsWith("home.")||p.Key is "home.workshop" or "home.takeoff"))
        {
            var a=anchor.Value;float x=250+(float)(a.X+35)*3.6f,y=300+(float)a.Y*5;
            _canvas.Box(x,y,8,8,DawnCanvas.Jade,.01f);_canvas.Text(DawnText.Get("Region_"+a.RegionId),x+12,y-3,.85f,depth:.008f);
        }
        _canvas.Box(250+(Position.X+35)*3.6f,300+Position.Y*5,10,10,DawnCanvas.Amber,.005f);
        _canvas.Text(DawnText.Get("MapHelp"),220,565,1,DawnCanvas.Muted,.01f);
    }
    private void DrawWorldMarkers()
    {
        foreach(var device in _sim.State.Devices.Values)
        {
            var type=_catalog.Devices[device.TypeId];vec2 p=Project(device.X+type.Width*.5,device.Y);
            _canvas.Text(type.Name,p.X-25,p.Y-12,.75f,DawnCanvas.Ink,.04f);
            if(!_linkingMode)continue;
            var input=Project(device.X,device.Y+type.Height*.5);var output=Project(device.X+type.Width,device.Y+type.Height*.5);
            _canvas.Box(input.X-5,input.Y-5,10,10,DawnCanvas.Amber,.04f);_canvas.Box(output.X-5,output.Y-5,10,10,DawnCanvas.Jade,.04f);
        }
        foreach(var link in _sim.State.Links.Values)
        {
            var path=FindLinkPath(link.SourceId,link.TargetId);if(path is null)continue;
            Color color=link.Buffer.Amount>=64?new Color(225,95,78):link.Buffer.Amount>48?DawnCanvas.Amber:DawnCanvas.Jade;
            foreach(var point in path){vec2 p=Project(point.X,point.Y);_canvas.Box(p.X-2,p.Y-2,4,4,color,.045f);}
        }
        foreach(var enemy in _save.EnemyStates.Values.Where(e=>!e.Defeated))
        {
            vec2 p=Project(enemy.X,enemy.Y-1.5);bool guardian=enemy.TypeId=="dawn.enemy.guardian";
            _canvas.Box(p.X-24,p.Y,48,5,new Color(35,20,20),.04f);_canvas.Box(p.X-24,p.Y,48*(float)(enemy.HP/(guardian?180:30)),5,new Color(210,95,74),.03f);
            if(_brains.TryGetValue(enemy.Id,out var brain)&&brain.Phase=="windup")_canvas.Text(DawnText.Get("Danger"),p.X-24,p.Y-24,1,DawnCanvas.Amber,.03f);
        }
        if(_gatherNode is not null&&_save.ResourceNodes.TryGetValue(_gatherNode,out var node))
        {vec2 p=Project(node.X,node.Y);_canvas.Box(p.X-24,p.Y+8,(float)_gatherProgress*48,5,DawnCanvas.Jade,.03f);}
    }
}
