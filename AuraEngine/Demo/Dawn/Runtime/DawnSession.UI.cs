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
    private int _productionPage, _linksPage, _craftingPage;
    private long _storageTransfer = 1;

    private void ReportUiAction(DawnActionResult result, string? success = null)
    {
        Result(result);
        if(result.Success)Toast(success??DawnText.Get("ActionCompleted"));
    }
    private void DrawActionFeedback()
    {
        if(_toastTime<=0)return;
        _canvas.Box(195,647,890,40,new col(15,29,33,248),.002f);
        _canvas.Text(_toast,210,659,.9f,DawnCanvas.Amber,.001f);
    }
    private vec2 Project(double x,double y)
    {
        vec2 screen=new vec2((float)x,(float)y)*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
        return(screen-_canvas.Offset)/_canvas.Scale;
    }
    public override void Draw(IFrameEventArgs args)
    {
        _canvas.Begin();
        DrawWorldMarkers();
        DrawCombatAndTravel();
        _canvas.Box(18,18,330,90,new col(12,28,32,235));
        _canvas.Text(DawnText.Get("Title"),32,28,1.4f,DawnCanvas.Jade);
        _canvas.Text(DawnText.Format("Health",Math.Ceiling(_save.PlayerHP)),32,59);
        _canvas.Box(32,86,280,6,new col(55,51,48));_canvas.Box(32,86,(float)_save.PlayerHP*2.8f,6,new col(192,104,88));
        var pool=_sim.State.EnergyPools.GetValueOrDefault(DawnMap.Area(Position.X));
        _canvas.Box(18,120,330,76,new col(12,28,32,235));
        _canvas.Text(DawnText.Format("Energy",pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0),32,132,.9f);
        _canvas.Text(DawnText.Format("Battery",_sim.State.BatteryEnergy),32,162,.9f,DawnCanvas.Jade);
        var quest=_catalog.Quests.Values.FirstOrDefault(q=>!_sim.State.CompletedQuests.Contains(q.Id));
        _canvas.Box(900,18,362,142,new col(12,28,32,235));
        _canvas.Text(quest?.Name??DawnText.Get("ChapterComplete"),918,32,1.1f,DawnCanvas.Amber);
        if(quest is not null)_canvas.Text(DawnText.Get("Hint_"+quest.Id.Split('.').Last()),918,65,.9f);
        _canvas.Text(DawnText.Get("ControlsFooter"),20,697,.9f,DawnCanvas.Muted);
        DrawQuickbar();
        if(_overlay.Length==0)
        {
            _canvas.HitArea(18,18,330,178,()=>{});
            _canvas.HitArea(900,18,362,142,()=>{});
            _canvas.HitArea(0,685,1280,35,()=>{});
            string[] keys={"ToolbarInventory","ToolbarCraft","ToolbarBook","ToolbarMap","ToolbarLinks","ToolbarPause"};
            string[] panels={"inventory","craft","book","map","links","pause"};
            for(int i=0;i<keys.Length;i++){string panel=panels[i];_canvas.Button(DawnText.Get(keys[i]),368+i*87,18,82,()=>{if(panel=="pause")PauseSession();else SetOverlay(panel=="book"&&!_save.BookAcquired?"controls":panel);},!_flying||panel=="pause");}
            _canvas.Button(DawnText.Get("ToolbarInteract"),1020,639,242,Interact,!_flying&&_placingType is null&&!_linkingMode);
            _canvas.Button(DawnText.Get("ToolbarBerry"),18,639,148,()=>Eat("dawn.berry"),!_flying);
            _canvas.Button(DawnText.Get("ToolbarMedicine"),176,639,148,()=>Eat("dawn.healing_paste"),!_flying);
        }
        if(_save.RunKind=="developer")_canvas.Text(DawnText.Format("DeveloperBadge",_save.CheckpointId),470,20,.9f,DawnCanvas.Amber);
        if(_linkingMode)_canvas.Text(DawnText.Get("LinkDragHint"),400,640,1,DawnCanvas.Amber);
        if(_placingType is not null)_canvas.Text(DawnText.Get("PlacementHint"),400,640,1,DawnCanvas.Amber);
        if(_flying){_canvas.Text(DawnText.Format("FlightProgress",Math.Round(_flightProgress*100)),455,120,1.2f,DawnCanvas.Jade);}
        if(_overlay.Length==0){DrawActionFeedback();return;}
        _canvas.Box(0,0,1280,720,new col(4,13,18,185),.025f);
        _canvas.Box(190,76,900,565,new col(17,34,39,250),.022f);
        _canvas.Box(190,76,900,3,DawnCanvas.Jade,.020f);
        _canvas.Text(DawnText.Get("Panel_"+_overlay),216,98,1.5f,DawnCanvas.Jade,.015f);
        if(_overlay is not "dialogue" and not "dead")_canvas.Button(DawnText.Get("Close"),940,94,120,()=>{if(_overlay=="pause")ResumeSession();else SetOverlay("");});
        switch(_overlay)
        {
            case "inventory":DrawInventory();break;
            case "craft":DrawCrafting();break;
            case "book":DrawBook();break;
            case "device":DrawDevice();break;
            case "storage":DrawStorage();break;
            case "tuning":DrawTuning();break;
            case "production":DrawProduction();break;
            case "links":DrawLinks();break;
            case "dialogue":
                _canvas.Text(DawnText.Get(_dialogue[_dialogueIndex]),225,200,1.2f);
                _canvas.Button(DawnText.Get("NextDialogue"),710,540,320,AdvanceDialogue);break;
            case "pause":
                _canvas.Text(DawnText.Get("PauseDescription"),220,180,1.1f);
                _canvas.Button(DawnText.Get("Resume"),220,300,340,ResumeSession);
                _canvas.Button(DawnText.Get("Save"),220,355,340,()=>{Save();Toast(DawnText.Get("Saved"));});
                _canvas.Button(DawnText.Get("CaptureScreen"),620,355,340,()=>{ResumeSession();_captureRequested=true;});
                _canvas.Button(DawnText.Get("BackToTitle"),220,410,340,()=>{Save();SceneData.World.Dispose();DawnModule.Current=null;GameStates.ChangeScene(new DawnTitleScene());});break;
            case "flight":
                _canvas.Text(DawnText.Format("FlightHelp",_sim.State.BatteryEnergy,_sim.IsGliderFireTuned?36:30,_sim.IsGliderFireTuned?72:60),220,180,1.1f);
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
        DrawActionFeedback();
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
            else if(_catalog.Items[stack.ItemId].Category is "weapon" or "equipment")
            {string instance=stack.InstanceId!;_canvas.Button(DawnText.Get("Equip"),x+5,y+45,116,()=>Equip(instance));}
        }
        _canvas.Text(DawnText.Get("Keys")+string.Join(" / ",inventory.KeyItems.Keys.Select(k=>_catalog.Items[k].Name)),220,552,.95f,DawnCanvas.Jade,.01f);
        _canvas.Button(DawnText.Get("EatBerry"),220,588,280,()=>Eat("dawn.berry"));
        _canvas.Button(DawnText.Get("ProductionOverview"),550,588,280,()=>SetOverlay("production"));
    }
    private void DrawCrafting()
    {
        var recipes=_catalog.Recipes.Values.Where(r=>r.Station=="hand").ToList();
        int pages=Math.Max(1,(recipes.Count+7)/8);_craftingPage=Math.Clamp(_craftingPage,0,pages-1);
        _canvas.Text(DawnText.Get("CraftingHelp"),220,150,.85f,DawnCanvas.Muted);
        int i=0;foreach(var recipe in recipes.Skip(_craftingPage*8).Take(8))
        {
            float x=220+(i%2)*420,y=185+(i/2)*88;i++;
            var r=recipe;bool unlocked=r.RequiredTechnology is null||_sim.State.UnlockedTech.Contains(r.RequiredTechnology);
            string output=_catalog.Items[r.Output].Name;
            _canvas.Button(DawnText.Format("CraftOutputLabel",output,r.OutputAmount),x,y,390,
                ()=>ReportUiAction(_sim.TryCraftHand(r.Id),DawnText.Format("CraftCompleted",output,r.OutputAmount)),unlocked);
            bool enough=r.Inputs.All(p=>_sim.Inventory.Count(p.Key)>=p.Value);
            _canvas.Text(string.Join(DawnText.Get("MaterialSeparator"),r.Inputs.Select(p=>DawnText.Format("MaterialStock",_catalog.Items[p.Key].Name,_sim.Inventory.Count(p.Key),p.Value))),x,y+42,.75f,enough?DawnCanvas.Muted:DawnCanvas.Amber,.012f);
            _canvas.Text(unlocked?DawnText.Get(enough?"CraftReady":"CraftMissing"):DawnText.Format("RequiresTechnology",_catalog.Technologies[r.RequiredTechnology!].Name),x,y+61,.75f,unlocked?DawnCanvas.Muted:DawnCanvas.Amber,.012f);
        }
        DrawPages(_craftingPage,pages,570,p=>_craftingPage=p);
    }
    private void DrawBook()
    {
        _canvas.Text(DawnText.Format("ResearchPoints",_sim.State.TechPoints,_sim.State.XP),220,150,1.1f,DawnCanvas.Amber,.01f);
        int i=0;foreach(var technology in _catalog.Technologies.Values)
        {
            var t=technology;float x=220+(i%2)*420,y=200+(i/2)*91;i++;
            bool learned=_sim.State.UnlockedTech.Contains(t.Id);
            _canvas.Button(DawnText.Format(learned?"LearnedTech":"LearnTech",t.Name,t.Cost),x,y,380,()=>ReportUiAction(_sim.TryResearch(t.Id)),!learned);
            _canvas.Text(DawnText.Get("Tech_"+t.Id.Split('.').Last()),x,y+45,.85f,DawnCanvas.Muted,.01f);
        }
    }
    private void DrawDevice()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var device)){SetOverlay("");return;}
        string id=device.Id;var type=_catalog.Devices[device.TypeId];
        _canvas.Text(DawnText.Format("DeviceStatus",type.Name,DawnText.Get("Status_"+device.Status),device.Durability,device.MaxDurability),220,151,1,DawnCanvas.Amber,.01f);
        _canvas.Text(DevicePowerSummary(device),220,178,.85f,DawnCanvas.Muted,.01f);
        int i=0;foreach(var recipe in _catalog.Recipes.Values.Where(r=>r.Station==device.TypeId))
        {
            string rid=recipe.Id;float ry=210+(i++)*70;
            bool unlocked=recipe.RequiredTechnology is null||_sim.State.UnlockedTech.Contains(recipe.RequiredTechnology);
            _canvas.Button(DawnText.Format(device.RecipeId==rid?"SelectedRecipeLabel":"SelectRecipeLabel",recipe.Name),220,ry,370,
                ()=>ReportUiAction(_sim.TrySetRecipe(id,rid),DawnText.Format("RecipeSelected",recipe.Name)),unlocked);
            _canvas.Text(unlocked?DawnText.Format("RecipeOutputSummary",_catalog.Items[recipe.Output].Name,recipe.OutputAmount,recipe.BaseSeconds,recipe.EnergyPerSecond)
                :DawnText.Format("RequiresTechnology",_catalog.Technologies[recipe.RequiredTechnology!].Name),220,ry+43,.76f,unlocked?DawnCanvas.Muted:DawnCanvas.Amber,.01f);
        }
        int iy=210;foreach(var input in device.Inputs)
        {
            string item=input.Key;long missing=_catalog.Recipes[device.RecipeId!].Inputs[item]-input.Value.Amount;
            _canvas.Text(DawnText.Format("DeviceInputStock",_catalog.Items[item].Name,input.Value.Amount,_catalog.Recipes[device.RecipeId!].Inputs[item],_sim.Inventory.Count(item)),620,iy,.8f,missing>_sim.Inventory.Count(item)?DawnCanvas.Amber:DawnCanvas.Muted,.01f);
            _canvas.Button(DawnText.Format("FeedMissing",Math.Max(0,missing)),620,iy+23,425,()=>ReportUiAction(_sim.TryFeedDevice(id,item,missing)),missing>0);iy+=66;
        }
        if(device.TypeId=="dawn.device.chest")_canvas.Button(DawnText.Get("OpenStorage"),620,210,425,()=>{_storagePage=0;SetOverlay("storage");});
        if(device.TypeId=="dawn.device.spirit_collector")_canvas.Text(DawnText.Get("CollectorOperationHelp"),220,220,.95f,DawnCanvas.Muted,.01f);
        if(i>0&&device.RecipeId is null)_canvas.Text(DawnText.Get("SelectRecipeFirst"),620,210,.9f,DawnCanvas.Amber,.01f);
        else if(i>0&&device.Inputs.Count==0)_canvas.Text(DawnText.Get("NoManualInput"),620,210,.9f,DawnCanvas.Muted,.01f);
        if(device.TypeId=="dawn.device.assembler")_canvas.Button(DawnText.Get("OpenTuning"),620,407,425,()=>{_tuningPage=0;_tuningTarget=null;SetOverlay("tuning");});
        var selected=device.RecipeId is null?null:_catalog.Recipes[device.RecipeId];
        _canvas.Text(selected is null?DawnText.Get("NoProductionRecipe"):DawnText.Format("CurrentProduction",device.ProgressSeconds,selected.BaseSeconds,_catalog.Items[selected.Output].Name,device.Output.Amount,device.Continuous?DawnText.Get("Continuous"):DawnText.Format("RemainingBatches",device.RemainingBatches)),220,442,.83f,DawnCanvas.Ink,.01f);
        _canvas.Text(DawnText.Format("DeviceActual",device.Last60SecondsOutput,device.Last60SecondsEnergy),220,465,.8f,DawnCanvas.Muted,.01f);
        bool production=i>0;
        _canvas.Button(DawnText.Get("TakeOutput"),220,493,240,()=>ReportUiAction(_sim.TryTakeOutput(id)),device.Output.Amount>0);
        _canvas.Button(DawnText.Format("SetLimitedCount",_limitedCount),490,493,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,false,_limitedCount)),production);
        _canvas.Button(DawnText.Get("SetContinuous"),760,493,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,true)),production);
        _canvas.Button(DawnText.Get("Repair"),220,543,240,()=>ReportUiAction(_sim.TryRepairDevice(id)));
        _canvas.Button(DawnText.Get("Dismantle"),490,543,240,()=>{var r=_sim.TryDismantleDevice(id);ReportUiAction(r);if(r.Success)SetOverlay("");});
        _canvas.Button(DawnText.Get("BeginLinking"),760,543,240,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
        _canvas.Text(DawnText.Get("RepairCostHint"),220,600,.8f,DawnCanvas.Muted,.01f);
        _canvas.Button(DawnText.Get("Minus"),490,589,54,()=>_limitedCount=Math.Max(0,_limitedCount-1),production);
        _canvas.Text(DawnText.Format("BatchSelection",_limitedCount),565,601,.85f,DawnCanvas.Muted,.01f);
        _canvas.Button(DawnText.Get("Plus"),750,589,54,()=>_limitedCount=Math.Min(999,_limitedCount+1),production);
    }
    private void DrawQuickbar()
    {
        var slots=_sim.Inventory.Capture().Slots;
        for(int i=0;i<8;i++)
        {
            int index=i;float x=350+i*76,y=639;
            _canvas.Box(x,y,70,45,index==_handSlot?new Color(47,83,75):new Color(18,37,41,235));
            _canvas.Text((i+1).ToString(),x+5,y+3,.65f,DawnCanvas.Amber);
            if(_overlay.Length==0)_canvas.HitArea(x,y,70,45,()=>{_handSlot=index;Save();});
            var item=slots[i];if(item is null)continue;
            string name=_catalog.Items[item.ItemId].Name;name=name.Length>4?name[..4]:name;
            _canvas.Text(name,x+5,y+17,.7f);_canvas.Text(item.Amount.ToString(),x+48,y+3,.65f,DawnCanvas.Muted);
        }
    }
    private void DrawStorage()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var chest)||chest.TypeId!="dawn.device.chest")return;
        string id=chest.Id;var items=_catalog.Items.Values.Where(i=>!i.Critical).ToList();
        int pages=(items.Count+5)/6;_storagePage=Math.Clamp(_storagePage,0,pages-1);
        _canvas.Text(DawnText.Get("StorageDescription"),220,150,.85f,DawnCanvas.Muted);
        _canvas.Text(DawnText.Get("TransferQuantity"),220,194,.9f,DawnCanvas.Muted);
        foreach(var choice in new[]{1L,10L,long.MaxValue})
        {
            long quantity=choice;float x=choice==1?550:choice==10?690:830;
            string label=QuantityLabel(choice);
            _canvas.Button(_storageTransfer==choice?DawnText.Format("SelectedQuantity",label):label,x,185,125,()=>_storageTransfer=quantity);
        }
        long used=ChestUsedSlots(chest);int inventoryUsed=_sim.Inventory.Capture().Slots.Count(s=>s is not null);
        _canvas.Text(DawnText.Format("StorageCapacity",used,inventoryUsed,chest.ChestOutputFilter is { } filter?_catalog.Items[filter].Name:DawnText.Get("NoFilter")),220,230,.8f,DawnCanvas.Jade);
        int row=0;foreach(var item in items.Skip(_storagePage*6).Take(6))
        {
            string iid=item.Id;long stock=chest.ChestStock.GetValueOrDefault(iid)?.Amount??0;
            float y=255+row++*46;
            _canvas.Text(DawnText.Format("StockCount",item.Name,stock,_sim.Inventory.Count(iid)),220,y+10,.8f);
            _canvas.Button(DawnText.Format("DepositQuantity",QuantityLabel(_storageTransfer)),550,y,125,()=>DepositChest(chest,iid),_sim.Inventory.Count(iid)>0);
            _canvas.Button(DawnText.Format("WithdrawQuantity",QuantityLabel(_storageTransfer)),690,y,125,()=>
            {
                var result=_sim.TryTakeChestItem(id,iid,_storageTransfer);
                ReportUiAction(result,DawnText.Format("StorageWithdrawn",_catalog.Items[iid].Name,result.Amount));
            },stock>0);
            _canvas.Button(DawnText.Get(chest.ChestOutputFilter==iid?"FilterSelected":"Filter"),830,y,215,()=>ReportUiAction(_sim.TrySetChestFilter(id,iid)),true);
        }
        _canvas.Button(DawnText.Get("PreviousPage"),220,552,180,()=>_storagePage--,_storagePage>0);
        _canvas.Text(DawnText.Format("Page",_storagePage+1,pages),430,564,.9f);
        _canvas.Button(DawnText.Get("NextPage"),600,552,180,()=>_storagePage++,_storagePage<pages-1);
        _canvas.Button(DawnText.Get("BackToDevice"),810,552,230,()=>SetOverlay("device"));
    }
    private void DrawTuning()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var assembler)||assembler.TypeId!="dawn.device.assembler"||Distance(assembler.X+1,assembler.Y+1,Position)>3)
        {_canvas.Text(DawnText.Get("NeedAssembler"),220,170);return;}
        var candidates=_sim.Inventory.Capture().Slots.Where(s=>s is not null&&(s.ItemId=="dawn.glider"||_catalog.Devices.Values.Any(d=>d.ItemId==s.ItemId&&d.Id is not "dawn.device.spirit_collector" and not "dawn.device.chest"))).Select(s=>s!).ToList();
        _canvas.Text(DawnText.Get("TuningDescription"),220,150,.95f,DawnCanvas.Muted);
        int pages=Math.Max(1,(candidates.Count+5)/6);_tuningPage=Math.Clamp(_tuningPage,0,pages-1);
        int row=0;foreach(var item in candidates.Skip(_tuningPage*6).Take(6))
        {
            string instance=item.InstanceId!;float y=222+row++*48;
            _canvas.Button(DawnText.Format("TuningInstance",_catalog.Items[item.ItemId].Name,item.Metadata?.Durability??100,item.Metadata?.MaxDurability??100),220,y,370,()=>_tuningTarget=instance,item.Metadata?.TuningId=="dawn.tuning.none");
        }
        var target=candidates.FirstOrDefault(i=>i.InstanceId==_tuningTarget);
        if(target is not null)
        {
            bool wing=target.ItemId=="dawn.glider";
            _canvas.Text(DawnText.Get(wing?"FireTuningDetails":"EarthTuningDetails"),625,240,1.05f,DawnCanvas.Amber);
            _canvas.Button(DawnText.Get("ConfirmTuning"),625,450,410,()=>{ReportUiAction(wing?_sim.TryTuneGliderWithFire(target.InstanceId):_sim.TryTunePackedDeviceWithEarth(target.InstanceId!));_tuningTarget=null;});
        }
        _canvas.Button(DawnText.Get("PreviousPage"),220,555,175,()=>_tuningPage--,_tuningPage>0);
        _canvas.Button(DawnText.Get("NextPage"),415,555,175,()=>_tuningPage++,_tuningPage<pages-1);
        _canvas.Button(DawnText.Get("BackToDevice"),625,555,410,()=>SetOverlay("device"));
    }
    private void DrawProduction()
    {
        _canvas.Text(DawnText.Get("ProductionDescription"),220,150,.95f,DawnCanvas.Muted);
        var devices=_sim.State.Devices.Values.OrderBy(d=>d.Id,StringComparer.Ordinal).ToList();
        int pages=Math.Max(1,(devices.Count+5)/6);_productionPage=Math.Clamp(_productionPage,0,pages-1);
        if(devices.Count==0)_canvas.Text(DawnText.Get("NoDevicesYet"),220,215,.95f,DawnCanvas.Muted);
        int row=0;foreach(var device in devices.Skip(_productionPage*6).Take(6))
        {
            var type=_catalog.Devices[device.TypeId];
            float y=200+row++*56;
            _canvas.Text(DawnText.Format("ProductionLocatedRow",type.Name,device.X,device.Y,DawnText.Get("Status_"+device.Status),device.Last60SecondsOutput,device.Last60SecondsEnergy),220,y,.85f);
            _canvas.Text(DevicePowerSummary(device),220,y+23,.73f,DawnCanvas.Muted);
        }
        DrawPages(_productionPage,pages,550,p=>_productionPage=p);
        _canvas.Text(DawnText.Format("AutomatedPlateCount",_sim.EventCount("automation","dawn.copper_plate")),220,605,.9f,DawnCanvas.Amber);
    }
    private void DrawLinks()
    {
        _canvas.Text(DawnText.Get("LogisticsWindowHelp"),220,150,.9f,DawnCanvas.Muted);
        _canvas.Button(DawnText.Get("BeginLinking"),760,180,280,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
        var links=_sim.State.Links.Values.OrderBy(l=>l.Id,StringComparer.Ordinal).ToList();
        int pages=Math.Max(1,(links.Count+3)/4);_linksPage=Math.Clamp(_linksPage,0,pages-1);
        if(links.Count==0)_canvas.Text(DawnText.Get("NoLinksYet"),220,245,.95f,DawnCanvas.Muted);
        int row=0;foreach(var link in links.Skip(_linksPage*4).Take(4))
        {
            string id=link.Id;float y=242+row++*70;
            _canvas.Text(DawnText.Format("LinkRoute",DeviceLocation(link.SourceId),DeviceLocation(link.TargetId)),220,y,.8f);
            _canvas.Text(DawnText.Format("LinkBuffer",_catalog.Items[link.ItemId].Name,link.Buffer.Amount),220,y+25,.85f,link.Buffer.Amount==64?DawnCanvas.Amber:DawnCanvas.Muted);
            _canvas.Button(DawnText.Get("TakeBuffer"),760,y+10,130,()=>ReportUiAction(_sim.TryTakeLinkBuffer(id)),link.Buffer.Amount>0);
            _canvas.Button(DawnText.Get("Remove"),910,y+10,130,()=>ReportUiAction(_sim.TryDismantleLink(id)));
        }
        DrawPages(_linksPage,pages,552,p=>_linksPage=p);
    }
    private void DrawPages(int page,int pages,float y,Action<int> change)
    {
        _canvas.Button(DawnText.Get("PreviousPage"),220,y,180,()=>change(page-1),page>0);
        _canvas.Text(DawnText.Format("Page",page+1,pages),435,y+12,.9f);
        _canvas.Button(DawnText.Get("NextPage"),600,y,180,()=>change(page+1),page<pages-1);
    }
    private string DeviceLocation(string id)
    {
        var device=_sim.State.Devices[id];
        return DawnText.Format("DeviceLocation",_catalog.Devices[device.TypeId].Name,device.X,device.Y);
    }
    private string DevicePowerSummary(DawnDeviceState device)
    {
        var pool=_sim.State.EnergyPools.GetValueOrDefault(device.AreaId);
        if(device.TypeId=="dawn.device.chest")return DawnText.Get("StorageNoPower");
        if(device.TypeId=="dawn.device.spirit_collector")return DawnText.Format("CollectorSupply",_catalog.Regions[device.RegionId].EnergySupplyPerSecond,pool?.Stored??0,pool?.SupplyPerSecond??0);
        if(device.RecipeId is null)return DawnText.Get("SelectRecipeFirst");
        double power=_catalog.Recipes[device.RecipeId].EnergyPerSecond;
        if(power<=0)return DawnText.Get("FuelNoPower");
        var type=_catalog.Devices[device.TypeId];double x=device.X+type.Width*.5,y=device.Y+type.Height*.5;
        bool covered=_sim.State.Devices.Values.Any(t=>
        {
            if(t.TypeId!="dawn.device.spirit_collector"||t.AreaId!=device.AreaId||t.Durability<=0)return false;
            var tower=_catalog.Devices[t.TypeId];double dx=t.X+tower.Width*.5-x,dy=t.Y+tower.Height*.5-y;
            return dx*dx+dy*dy<=DawnSimulation.CollectorRadius*DawnSimulation.CollectorRadius;
        });
        return covered?DawnText.Format("DevicePowerCovered",power,pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0):DawnText.Format("DevicePowerUncovered",DawnSimulation.CollectorRadius);
    }
    private long ChestUsedSlots(DawnDeviceState chest)=>chest.ChestStock.Sum(p=>(p.Value.Amount+_catalog.Items[p.Key].StackLimit-1)/_catalog.Items[p.Key].StackLimit);
    private static string QuantityLabel(long quantity)=>quantity==long.MaxValue?DawnText.Get("QuantityAll"):quantity.ToString();
    private void DepositChest(DawnDeviceState chest,string itemId)
    {
        long owned=_sim.Inventory.Count(itemId),stock=chest.ChestStock.GetValueOrDefault(itemId)?.Amount??0;
        int limit=_catalog.Items[itemId].StackLimit;
        long tail=stock%limit==0?0:limit-stock%limit;
        long space=Math.Max(0,(24-ChestUsedSlots(chest))*limit+tail);
        if(space==0){Toast(DawnText.Get("StorageChestFull"));Sounds.UIError.Play(.20f,0,0);return;}
        long requested=Math.Min(_storageTransfer,owned),amount=Math.Min(space,requested);
        var result=_sim.TryFeedDevice(chest.Id,itemId,amount);
        ReportUiAction(result,DawnText.Format(amount<requested?"StorageDepositedPartial":"StorageDeposited",_catalog.Items[itemId].Name,result.Amount));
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
