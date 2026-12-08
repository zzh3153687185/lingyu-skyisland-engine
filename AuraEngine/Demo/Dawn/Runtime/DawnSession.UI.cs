using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private int _productionPage, _linksPage, _deviceRecipePage, _deviceInputPage;
    private long _storageTransfer = 1;
    private string? _deviceUiId;
    private DawnSimulation.CollectorDismantleQuote? _collectorDismantleQuote;

    private void RequestDismantle(string id)
    {
        var quote=_sim.QuoteCollectorDismantle(id);
        if(quote is not null){_collectorDismantleQuote=quote;SetOverlay("collector_confirm");return;}
        var result=_sim.TryDismantleDevice(id);ReportUiAction(result);if(result.Success)SetOverlay("");
    }

    private void ConfirmCollectorDismantle()
    {
        var quote=_collectorDismantleQuote;
        _collectorDismantleQuote=null;
        if(quote is null){SetOverlay("");return;}
        var result=_sim.TryDismantleDevice(quote.DeviceId,quote);
        SetOverlay("");ReportUiAction(result);
    }

    private static float UiTextWidth(string text,float size=1)
    {
        if(text.Any(c=>c>='\u2E80'))size=MathF.Max(1,size);
        return Fonts.Unifont.MeasureString(text).X*size*16f/Fonts.Unifont.Font.LineSpacing;
    }
    private static string FitUiText(string text,float width,float size=1)
    {
        if(UiTextWidth(text,size)<=width)return text;
        string ellipsis=DawnText.Get("UiEllipsis");
        int length=text.Length;
        while(length>0&&UiTextWidth(text[..length]+ellipsis,size)>width)length--;
        return text[..length]+ellipsis;
    }
    private void UiButton(string text,float x,float y,float width,Action action,bool enabled=true)
    {
        // Disabled controls still own their rectangle; clicks must not reach the world.
        _canvas.HitArea(x,y,width,38,()=>{});
        _canvas.Button(FitUiText(text,width-24),x,y,width,action,enabled);
    }
    private void UiItemButton(string itemId,string text,float x,float y,float width,Action action,bool enabled=true)
    {
        bool icon=_canvas.HasItemIcon(itemId);
        _canvas.HitArea(x,y,width,38,()=>{});
        _canvas.Button(FitUiText(text,width-(icon?60:24)),x,y,width,action,enabled,icon?itemId:null);
    }
    private void UiTextBlock(string text,float x,float y,float width,float size=1,col? color=null,int maxLines=3,float depth=.01f)
    {
        float lineHeight=MathF.Max(1,size)*16+4;
        var line=new StringBuilder();int row=0;
        foreach(char character in text.Replace("\r", ""))
        {
            if(character=='\n'||UiTextWidth(line.ToString()+character,size)>width)
            {
                _canvas.Text(row==maxLines-1?FitUiText(line.ToString()+DawnText.Get("UiEllipsis"),width,size):line.ToString(),x,y+row*lineHeight,size,color,depth);
                if(++row>=maxLines)return;
                line.Clear();if(character=='\n')continue;
            }
            line.Append(character);
        }
        if(line.Length>0&&row<maxLines)_canvas.Text(line.ToString(),x,y+row*lineHeight,size,color,depth);
    }
    private void ReportUiAction(DawnActionResult result, string? success = null,DawnAudioCue cue=DawnAudioCue.Interact)
    {
        Result(result,cue);
        if(result.Success)Toast(success??DawnText.Get("ActionCompleted"),success:true);
    }
    private void DrawActionFeedback()
    {
        DrawQaPauseBadge();
        if(_toastTime<=0)return;
        float fade=_reduceLocatorMotion?1:Math.Clamp((float)Math.Min((4-_toastTime)/.12,_toastTime/.22),0,1);
        col accent=_toastFailure?new col(248,149,119):_toastSuccess?DawnCanvas.Jade:DawnCanvas.Ink;
        _canvas.Skin(_toastFailure?"toast_fail":_toastSuccess?"toast_ok":"panel_soft",18,685,1244,35,.002f,col.White*fade);
        if(_toastFailure||_toastSuccess)
            _canvas.Picture("Demo/Dawn/Art/UI/icon_"+(_toastFailure?"fail":"check")+".png",28,688,28,28,col.White*fade,.0015f);
        else _canvas.Text("·",34,691,1.2f,accent*fade,.001f);
        _canvas.Text(FitUiText(_toast,1170,1.15f),66,692,1.15f,accent*fade,.001f);
    }
    private vec2 Project(double x,double y)
    {
        vec2 screen=new vec2((float)x,(float)y)*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
        return(screen-_canvas.Offset)/_canvas.Scale;
    }
    public override void Draw(IFrameEventArgs args)
    {
        _canvas.ReduceMotion = _reduceLocatorMotion;
        _canvas.Begin();
        if(_overlay=="portal_transition"){DrawPortalPresentation();DrawActionFeedback();return;}
        if(_overlay=="ending"){DrawChapterEnding();DrawActionFeedback();return;}
        if(_overlay=="dialogue"){DrawStoryDialogue();DrawActionFeedback();return;}
        var combat=ResolveTargetCombat();
        var placement=ResolvePlacementPreview();
        var productionDevice=ProductionPanelDevice();
        bool productionPanel=productionDevice is not null || DeviceRemoved;
        var hud=new DawnHudVisibility(_overlay.Length==0,_save.RunKind=="developer",
            combat.Enemy is not null||combat.Candidate is not null,
            _overlay.Length==0&&(_placingType is not null||_linkingMode),
            placement is not null,
            _flying,_flying&&_overlay.Length==0,_qaAutoPause&&_overlay.Length==0,_qaPaused,productionPanel,CompactStatus:!ShowJourneyPower);
        var labelObstacles = _worldCaptionObstacles;
        labelObstacles.Clear();
        foreach (var machine in _sim.State.Devices.Values)
            labelObstacles.Add(ProjectDeviceBounds(machine));
        if (productionDevice?.TypeId == "dawn.device.spirit_collector") DrawCollectorRange(productionDevice, hud, labelObstacles);
        DrawWorldMarkers(hud, productionDevice, labelObstacles);
        if (productionDevice is not null) DrawDeviceLocator(productionDevice, hud, labelObstacles);
        DrawPlacementPreview(placement);
        DrawCombatAndTravel();
        DrawTargetCombat(combat.Enemy,combat.Candidate);
        var opening = ResolveOpeningGuide(_save, _sim, _catalog, Position);
        if(_overlay.Length==0&&!_flying)DrawWorldObjectiveAndGather(hud, opening);
        var status = JourneyStatusBounds();
        var questArea=productionPanel?DawnHudLayout.DevicePanelQuest:DawnHudLayout.Quest;
        DrawJourneyHud(status,questArea,opening);
        _canvas.Box(0,685,1280,35,new col(12,28,32,235));
        if(_toastTime<=0)_canvas.Text(DawnText.Get("ControlsFooter"),20,697,.9f,DawnCanvas.Muted);
        DrawQuickbar();
        if (_overlay.Length == 0 || productionDevice is not null) DrawClaimReceipt();
        if(_overlay.Length==0)
        {
            _canvas.HitArea(status.X,status.Y,status.Width,status.Height,()=>{});
            _canvas.HitArea(questArea.X,questArea.Y,questArea.Width,questArea.Height,()=>{});
            _canvas.HitArea(0,685,1280,35,()=>{if(!_flying)SetOverlay("controls");});
            string[] keys={"ToolbarInventory","ToolbarCraft","ToolbarBookShort","ToolbarMap","ToolbarLinks","ToolbarPause"};
            string[] panels={"inventory","craft","book","map","links","pause"};
            string?[] shortcuts={"I","C","B","M","L",null};
            for(int i=0;i<keys.Length;i++)
            {
                int index=i;string panel=panels[index];float x=368+i*87;
                string title=DawnText.Get(keys[index]).Split(' ')[0];
                _canvas.HitArea(x,18,82,38,()=>{});
                _canvas.Button(title,x,18,82,()=>{if(panel=="pause")PauseSession();else SetOverlay(panel=="book"&&!_save.BookAcquired?"controls":panel);},!_flying||panel=="pause",interfaceIcon:panel,shortcut:shortcuts[index]);
            }
            bool canInteract=!_flying&&_placingType is null&&!_linkingMode;
            UiButton(DawnText.Get("ToolbarInteract"),1020,639,242,Interact,canInteract);
            _canvas.Picture("Demo/Dawn/Art/UI/ui_interact.png",1220,645,24,24,canInteract?col.White:col.White*.45f,.035f);
            UiButton(DawnText.Get("ToolbarBerry"),18,639,148,()=>Eat("dawn.berry"),!_flying);
            UiButton(DawnText.Get("ToolbarMedicine"),176,639,148,()=>Eat("dawn.healing_paste"),!_flying);
        }
        if(_save.RunKind=="developer")_canvas.Text(DawnText.Format("DeveloperBadge",_save.CheckpointId),368,68,.9f,DawnCanvas.Amber);
        if(_overlay.Length==0&&(_placingType is not null||_linkingMode))
        {
            string hint=DawnText.Get(_placingType is not null?"PlacementHint":"LinkDragHint");
            int separator=hint.IndexOf('：');
            if(separator>=0)hint=hint[..(separator+1)]+"\n"+hint[(separator+1)..];
            rect hintArea=DawnHudLayout.PlacementHint;
            _canvas.Box(hintArea.X,hintArea.Y,hintArea.Width,hintArea.Height,new col(12,28,32,245),.035f);
            _canvas.HitArea(hintArea.X,hintArea.Y,hintArea.Width,hintArea.Height,()=>{});
            UiTextBlock(hint,210,519,860,1,DawnCanvas.Amber,2);
        }
        if(_flying)
        {
            rect progressArea=DawnHudLayout.FlightProgress;
            _canvas.Box(progressArea.X,progressArea.Y,progressArea.Width,progressArea.Height,new col(12,28,32,235),.05f);
            _canvas.Text(DawnText.Format("FlightProgress",Math.Round(_flightProgress*100)),465,120,1.2f,DawnCanvas.Jade,.04f);
            DrawFlightControls();
        }
        if(_overlay.Length==0){DrawActionFeedback();return;}
        _canvas.HitArea(0,0,1280,720,()=>{});
        if(productionDevice is not null)
        {
            // Draw the sliding anchor behind the opaque panel, which masks the covered portion.
            DrawLocatorAnchor();
            DrawProductionPanel(productionDevice);
            DrawActionFeedback();
            return;
        }
        if (DeviceRemoved)
        {
            var side = DawnHudLayout.DevicePanel;
            _canvas.Box(side.X, side.Y, side.Width, side.Height, new col(18, 34, 38, 253));
            _canvas.Text(FitUiText(DawnText.Format("DeviceLocatorRemoved", _locatorName + _locatorSuffix), 300), 834, 30);
            UiButton(DawnText.Get("Close"), 1148, 26, 96, () => SetOverlay(""));
            return;
        }
        if (IsJournal(_overlay)) { DrawJournal(); DrawActionFeedback(); return; }
        _canvas.Box(0,0,1280,720,new col(4,13,18,185),.025f);
        _canvas.Skin("panel",190,76,900,565,.022f);
        _canvas.Box(190,76,900,3,DawnCanvas.Jade,.020f);
        bool pageIcon=_overlay is "inventory" or "craft" or "book" or "links" or "map" or "pause";
        if(pageIcon)_canvas.Picture("Demo/Dawn/Art/UI/ui_"+_overlay+".png",214,94,32,32,depth:.015f);
        _canvas.Text(DawnText.Get("Panel_"+_overlay),pageIcon?256:216,98,1.5f,DawnCanvas.Jade,.015f);
        if(_overlay!="dead")UiButton(DawnText.Get("Close"),940,94,120,()=>{if(_overlay=="pause")ResumeSession();else SetOverlay("");});
        switch(_overlay)
        {
            case "device":DrawDevice();break;
            case "collector_confirm":
                if(_collectorDismantleQuote is { } quote)
                {
                    UiTextBlock(DawnText.Format("CollectorDismantleHelp",quote.StoredEnergy),220,180,820,1.1f,DawnCanvas.Amber,4);
                    UiButton(DawnText.Get("CollectorDismantleConfirm"),220,390,340,ConfirmCollectorDismantle);
                    UiButton(DawnText.Get("CollectorDismantleCancel"),620,390,340,()=>SetOverlay("device"));
                }
                break;
            case "storage":DrawStorage();break;
            case "tuning":DrawTuning();break;
            case "production":DrawProduction();break;
            case "links":DrawLinks();break;
            case "pause":
                _canvas.Text(DawnText.Get("PauseDescription"),220,180,1.1f);
                UiButton(DawnText.Get("Resume"),220,300,340,ResumeSession);
                UiButton(DawnText.Get("Save"),220,355,340,()=>{Save();Toast(DawnText.Get("Saved"));});
                UiButton(DawnText.Get("CaptureScreen"),620,355,340,()=>{ResumeSession();_captureRequested=true;});
                DrawWindowSizeControls();
                UiButton(DawnText.Get(_audio.Muted?"AudioUnmute":"AudioMute"),620,518,340,()=>_audio.Muted=!_audio.Muted);
                UiButton(DawnText.Get(_reduceLocatorMotion ? "LocatorMotionEnable" : "LocatorMotionDisable"),
                    620, 568, 340, () => _reduceLocatorMotion = !_reduceLocatorMotion);
                UiButton(DawnText.Get("BackToTitle"),220,410,340,()=>{Save();SceneData.World.Dispose();DawnModule.Current=null;GameStates.ChangeScene(new DawnTitleScene());});break;
            case "flight":
            {
                bool requireReturnReserve=DawnMap.Area(Position.X)=="dawn.main";
                var check=_sim.CheckFlightEnergy(requireReturnReserve);
                double required=_sim.FlightEnergyCost*(requireReturnReserve?2:1);
                UiTextBlock(DawnText.Format("FlightHelp",_sim.State.BatteryEnergy,_sim.FlightEnergyCost,required),220,180,820,1.1f,maxLines:7);
                UiTextBlock(DawnText.Get(requireReturnReserve?"FlightOutboundReserve":"FlightInboundReserve"),220,350,820,1,DawnCanvas.Jade,2);
                if(!check.Success)UiTextBlock(DawnText.Get("Error_"+check.Code),220,405,820,1,DawnCanvas.Amber,2);
                DrawFlightPreparation();
                UiButton(DawnText.Get("Takeoff"),220,550,340,StartFlight,check.Success);break;
            }
            case "flight_abort":
            {
                var returnCheck=CheckFlightReturn();
                UiTextBlock(DawnText.Get("FlightAbortHelp"),220,180,820,1.1f,maxLines:6);
                if(!returnCheck.Success)UiTextBlock(DawnText.Format("FlightAbortReturnBlocked",_sim.State.BatteryEnergy,_sim.FlightEnergyCost),220,300,820,1,DawnCanvas.Amber,3);
                UiButton(DawnText.Get("ReturnFlight"),220,390,340,ConfirmFlightReturn,returnCheck.Success);break;
            }
            case "portal":
                DrawPortalConfirmation();break;
            case "dead":
                _canvas.Text(DawnText.Get("DeathHelp"),220,180,1.1f);
                UiButton(DawnText.Get("Awaken"),220,440,340,()=>SetOverlay(""));break;
            case "ending":
                DrawChapterEnding();break;
            case "map":DrawMap();break;
            default:_canvas.Text(DawnText.Get("AllControls"),220,170,1.1f);break;
        }
        DrawActionFeedback();
    }
    private void DrawDevice()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var device)){SetOverlay("");return;}
        string id=device.Id;var type=_catalog.Devices[device.TypeId];
        if(_deviceUiId!=id){_deviceUiId=id;_deviceRecipePage=0;_deviceInputPage=0;}
        _canvas.Text(FitUiText(DawnText.Format("DeviceStatus",type.Name,DawnText.Get("Status_"+device.Status),device.Durability,device.MaxDurability),840),220,151,1,DawnCanvas.Amber,.01f);
        UiTextBlock(DevicePowerSummary(device),220,177,840,1,DawnCanvas.Muted,2);
        var recipes=_catalog.Recipes.Values.Where(r=>r.Station==device.TypeId).ToList();
        int recipePages=Math.Max(1,(recipes.Count+1)/2);_deviceRecipePage=Math.Clamp(_deviceRecipePage,0,recipePages-1);
        int row=0;foreach(var recipe in recipes.Skip(_deviceRecipePage*2).Take(2))
        {
            string rid=recipe.Id;float y=224+row++*86;
            bool unlocked=recipe.RequiredTechnology is null||_sim.State.UnlockedTech.Contains(recipe.RequiredTechnology);
            UiItemButton(recipe.Output,DawnText.Format(device.RecipeId==rid?"SelectedRecipeLabel":"SelectRecipeLabel",recipe.Name),220,y,390,
                ()=>{var result=_sim.TrySetRecipe(id,rid);ReportUiAction(result,DawnText.Format("RecipeSelected",recipe.Name));if(result.Success)_deviceInputPage=0;},unlocked);
            UiTextBlock(unlocked?DawnText.Format("RecipeOutputSummary",_catalog.Items[recipe.Output].Name,recipe.OutputAmount,recipe.BaseSeconds,recipe.EnergyPerSecond)
                :DawnText.Format("RequiresTechnology",_catalog.Technologies[recipe.RequiredTechnology!].Name),220,y+42,390,1,unlocked?DawnCanvas.Muted:DawnCanvas.Amber,2);
        }
        var selected=device.RecipeId is null?null:_catalog.Recipes[device.RecipeId];
        var inputs=selected?.Inputs.ToList()??new List<KeyValuePair<string,long>>();
        int inputPages=Math.Max(1,(inputs.Count+1)/2);_deviceInputPage=Math.Clamp(_deviceInputPage,0,inputPages-1);
        row=0;foreach(var input in inputs.Skip(_deviceInputPage*2).Take(2))
        {
            string item=input.Key;long stored=device.Inputs.GetValueOrDefault(item)?.Amount??0,missing=Math.Max(0,input.Value-stored);
            float y=224+row++*86;
            UiTextBlock(DawnText.Format("DeviceInputStock",_catalog.Items[item].Name,stored,input.Value,_sim.Inventory.Count(item)),640,y,405,1,missing>_sim.Inventory.Count(item)?DawnCanvas.Amber:DawnCanvas.Muted,2);
            UiButton(DawnText.Format("FeedMissing",missing),640,y+42,405,()=>ReportUiAction(_sim.TryFeedDevice(id,item,missing)),missing>0);
        }
        if(recipePages>1)DrawCompactPages(_deviceRecipePage,recipePages,220,400,390,p=>_deviceRecipePage=p);
        if(inputPages>1)DrawCompactPages(_deviceInputPage,inputPages,640,400,405,p=>_deviceInputPage=p);
        if(device.TypeId=="dawn.device.chest")UiButton(DawnText.Get("OpenStorage"),640,238,405,()=>{_storagePage=0;SetOverlay("storage");});
        if(device.TypeId=="dawn.device.spirit_collector")UiTextBlock(DawnText.Get("CollectorOperationHelp"),220,230,820,1,DawnCanvas.Muted,4);
        if(recipes.Count>0&&selected is null)UiTextBlock(DawnText.Get("SelectRecipeFirst"),640,230,405,1,DawnCanvas.Amber,2);
        else if(recipes.Count>0&&inputs.Count==0)UiTextBlock(DawnText.Get("NoManualInput"),640,230,405,1,DawnCanvas.Muted,2);
        _canvas.Text(FitUiText(selected is null?DawnText.Get("NoProductionRecipe"):DawnText.Format("CurrentProduction",device.ProgressSeconds,selected.BaseSeconds,_catalog.Items[selected.Output].Name,device.Output.Amount,device.Continuous?DawnText.Get("Continuous"):DawnText.Format("RemainingBatches",device.RemainingBatches)),840),220,448,1,DawnCanvas.Ink,.01f);
        _canvas.Text(DawnText.Format("DeviceActual",device.Last60SecondsOutput,device.Last60SecondsEnergy),220,473,1,DawnCanvas.Muted,.01f);
        bool production=recipes.Count>0;
        bool hasOutput=device.TypeId=="dawn.device.chest"
            ?device.ChestOutputFilter is string filter&&(device.ChestStock.GetValueOrDefault(filter)?.Amount??0)>0
            :device.Output.Amount>0;
        UiButton(DawnText.Get("TakeOutput"),220,498,240,()=>ReportUiAction(_sim.TryTakeOutput(id)),hasOutput);
        UiButton(DawnText.Format("SetLimitedCount",_limitedCount),490,498,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,false,_limitedCount)),production);
        UiButton(DawnText.Get("SetContinuous"),760,498,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,true)),production);
        UiButton(DawnText.Get("Repair"),220,544,195,()=>ReportUiAction(_sim.TryRepairDevice(id)));
        UiButton(DawnText.Get("Dismantle"),425,544,195,()=>RequestDismantle(id));
        UiButton(DawnText.Get("BeginLinking"),630,544,195,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
        UiButton(DawnText.Get("OpenTuning"),835,544,210,()=>{_tuningPage=0;_tuningTarget=null;SetOverlay("tuning");},device.TypeId=="dawn.device.assembler");
        UiButton(DawnText.Get("Minus"),220,590,54,()=>_limitedCount=Math.Max(0,_limitedCount-1),production);
        _canvas.Text(DawnText.Format("BatchSelection",_limitedCount),286,602,1,DawnCanvas.Muted,.01f);
        UiButton(DawnText.Get("Plus"),440,590,54,()=>_limitedCount=Math.Min(999,_limitedCount+1),production);
        UiTextBlock(DawnText.Get("RepairCostHint"),520,592,525,1,DawnCanvas.Muted,2);
    }
    private void DrawCompactPages(int page,int pages,float x,float y,float width,Action<int> change)
    {
        UiButton(DawnText.Get("PreviousPage"),x,y,112,()=>change(page-1),page>0);
        _canvas.Text(DawnText.Format("Page",page+1,pages),x+130,y+11,1,DawnCanvas.Muted,.01f);
        UiButton(DawnText.Get("NextPage"),x+width-112,y,112,()=>change(page+1),page<pages-1);
    }
    private void DrawQuickbar()
    {
        var slots=_sim.Inventory.Capture().Slots;
        _canvas.Skin("panel",338,639,662,45,.09f);
        if(_overlay.Length==0)_canvas.HitArea(338,639,662,45,()=>{});
        for(int i=0;i<8;i++)
        {
            int index=i;float x=344+i*82,y=639;
            _canvas.Skin(index==_handSlot?"slot_selected":slots[i] is null?"slot_empty":"slot",x,y,76,45,.08f);
            _canvas.Text((i+1).ToString(),x+5,y+3,.65f,DawnCanvas.Amber);
            if(_overlay.Length==0)_canvas.HitArea(x,y,76,45,()=>{_handSlot=index;Save();});
            var item=slots[i];if(item is null)continue;
            _canvas.ItemIcon(item.ItemId,x+24,y+2,24,20,depth:.05f);
            string name=FitUiText(_catalog.Items[item.ItemId].Name,64);
            _canvas.Text(name,x+3,y+20,1);_canvas.Text(item.Amount.ToString(),x+48,y+3,.65f,DawnCanvas.Muted);
        }
    }
    private void DrawStorage()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var chest)||chest.TypeId!="dawn.device.chest")return;
        string id=chest.Id;var items=_catalog.Items.Values.Where(i=>!i.Critical).ToList();
        int pages=Math.Max(1,(items.Count+4)/5);_storagePage=Math.Clamp(_storagePage,0,pages-1);
        UiTextBlock(DawnText.Get("StorageDescription"),220,150,840,1,DawnCanvas.Muted,2);
        _canvas.Text(DawnText.Get("TransferQuantity"),220,194,.9f,DawnCanvas.Muted);
        foreach(var choice in new[]{1L,10L,long.MaxValue})
        {
            long quantity=choice;float x=choice==1?550:choice==10?690:830;
            string label=QuantityLabel(choice);
            UiButton(_storageTransfer==choice?DawnText.Format("SelectedQuantity",label):label,x,185,125,()=>_storageTransfer=quantity);
        }
        long used=ChestUsedSlots(chest);int inventoryUsed=_sim.Inventory.Capture().Slots.Count(s=>s is not null);
        _canvas.Text(FitUiText(DawnText.Format("StorageCapacity",used,inventoryUsed,chest.ChestOutputFilter is { } filter?_catalog.Items[filter].Name:DawnText.Get("NoFilter")),840),220,238,1,DawnCanvas.Jade);
        int row=0;foreach(var item in items.Skip(_storagePage*5).Take(5))
        {
            string iid=item.Id;long stock=chest.ChestStock.GetValueOrDefault(iid)?.Amount??0;
            float y=270+row++*52;
            UiTextBlock(DawnText.Format("StockCount",item.Name,stock,_sim.Inventory.Count(iid)),220,y+5,315,1,maxLines:2);
            UiButton(DawnText.Format("DepositQuantity",QuantityLabel(_storageTransfer)),550,y,125,()=>DepositChest(chest,iid),_sim.Inventory.Count(iid)>0);
            UiButton(DawnText.Format("WithdrawQuantity",QuantityLabel(_storageTransfer)),690,y,125,()=>
            {
                var result=_sim.TryTakeChestItem(id,iid,_storageTransfer);
                ReportUiAction(result,DawnText.Format("StorageWithdrawn",_catalog.Items[iid].Name,result.Amount));
            },stock>0);
            UiButton(DawnText.Get(chest.ChestOutputFilter==iid?"FilterSelected":"Filter"),830,y,215,()=>ReportUiAction(_sim.TrySetChestFilter(id,iid)),true);
        }
        UiButton(DawnText.Get("PreviousPage"),220,552,180,()=>_storagePage--,_storagePage>0);
        _canvas.Text(DawnText.Format("Page",_storagePage+1,pages),430,564,.9f);
        UiButton(DawnText.Get("NextPage"),600,552,180,()=>_storagePage++,_storagePage<pages-1);
        UiButton(DawnText.Get("BackToDevice"),810,552,230,()=>SetOverlay("device"));
    }
    private void DrawTuning()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var assembler)||assembler.TypeId!="dawn.device.assembler"||Distance(assembler.X+1,assembler.Y+1,Position)>3)
        {_canvas.Text(DawnText.Get("NeedAssembler"),220,170);return;}
        var candidates=_sim.Inventory.Capture().Slots.Where(s=>s is not null&&(s.ItemId=="dawn.glider"||_catalog.Devices.Values.Any(d=>d.ItemId==s.ItemId&&d.Id is not "dawn.device.spirit_collector" and not "dawn.device.chest"))).Select(s=>s!).ToList();
        UiTextBlock(DawnText.Get("TuningDescription"),220,150,840,1,DawnCanvas.Muted,3);
        int pages=Math.Max(1,(candidates.Count+5)/6);_tuningPage=Math.Clamp(_tuningPage,0,pages-1);
        int row=0;foreach(var item in candidates.Skip(_tuningPage*6).Take(6))
        {
            string instance=item.InstanceId!;float y=222+row++*48;
            UiButton(DawnText.Format("TuningInstance",_catalog.Items[item.ItemId].Name,item.Metadata?.Durability??100,item.Metadata?.MaxDurability??100),220,y,370,()=>_tuningTarget=instance,item.Metadata?.TuningId=="dawn.tuning.none");
        }
        var target=candidates.FirstOrDefault(i=>i.InstanceId==_tuningTarget);
        if(target is not null)
        {
            bool wing=target.ItemId=="dawn.glider";
            UiTextBlock(DawnText.Get(wing?"FireTuningDetails":"EarthTuningDetails"),625,224,410,1,DawnCanvas.Amber,10);
            UiButton(DawnText.Get("ConfirmTuning"),625,450,410,()=>{ReportUiAction(wing?_sim.TryTuneGliderWithFire(target.InstanceId):_sim.TryTunePackedDeviceWithEarth(target.InstanceId!));_tuningTarget=null;});
        }
        UiButton(DawnText.Get("PreviousPage"),220,555,175,()=>_tuningPage--,_tuningPage>0);
        UiButton(DawnText.Get("NextPage"),415,555,175,()=>_tuningPage++,_tuningPage<pages-1);
        UiButton(DawnText.Get("BackToDevice"),625,555,410,()=>SetOverlay("device"));
    }
    private void DrawPages(int page,int pages,float y,Action<int> change)
    {
        UiButton(DawnText.Get("PreviousPage"),220,y,180,()=>change(page-1),page>0);
        _canvas.Text(DawnText.Format("Page",page+1,pages),435,y+12,.9f);
        UiButton(DawnText.Get("NextPage"),600,y,180,()=>change(page+1),page<pages-1);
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
        return HasCollectorCoverage(device)?DawnText.Format("DevicePowerCovered",power,pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0):DawnText.Format("DevicePowerUncovered",DawnSimulation.CollectorRadius);
    }

    private bool HasCollectorCoverage(DawnDeviceState device)
    {
        var type=_catalog.Devices[device.TypeId];double x=device.X+type.Width*.5,y=device.Y+type.Height*.5;
        return HasCollectorCoverage(device.AreaId, x, y);
    }
    private bool HasCollectorCoverage(string areaId, double x, double y)
    {
        return _sim.State.Devices.Values.Any(t=>
        {
            if(t.TypeId!="dawn.device.spirit_collector"||t.AreaId!=areaId||t.Durability<=0)return false;
            var tower=_catalog.Devices[t.TypeId];double dx=t.X+tower.Width*.5-x,dy=t.Y+tower.Height*.5-y;
            return dx*dx+dy*dy<=DawnSimulation.CollectorRadius*DawnSimulation.CollectorRadius;
        });
    }
    private long ChestUsedSlots(DawnDeviceState chest)=>chest.ChestStock.Sum(p=>(p.Value.Amount+_catalog.Items[p.Key].StackLimit-1)/_catalog.Items[p.Key].StackLimit);
    private static string QuantityLabel(long quantity)=>quantity==long.MaxValue?DawnText.Get("QuantityAll"):quantity.ToString();
    private void DepositChest(DawnDeviceState chest,string itemId)
    {
        long owned=_sim.Inventory.Count(itemId),stock=chest.ChestStock.GetValueOrDefault(itemId)?.Amount??0;
        int limit=_catalog.Items[itemId].StackLimit;
        long tail=stock%limit==0?0:limit-stock%limit;
        long space=Math.Max(0,(24-ChestUsedSlots(chest))*limit+tail);
        if(space==0){Toast(DawnText.Get("StorageChestFull"));_audio.Play(DawnAudioCue.Error);return;}
        long requested=Math.Min(_storageTransfer,owned),amount=Math.Min(space,requested);
        var result=_sim.TryFeedDevice(chest.Id,itemId,amount);
        ReportUiAction(result,DawnText.Format(amount<requested?"StorageDepositedPartial":"StorageDeposited",_catalog.Items[itemId].Name,result.Amount));
    }
    private readonly List<rect> _worldCaptionObstacles = new();

    private void DrawWorldMarkers(DawnHudVisibility hud, DawnDeviceState? locatedDevice, List<rect> labelObstacles)
    {
        foreach(var device in _sim.State.Devices.Values)
        {
            var type=_catalog.Devices[device.TypeId];
            if (device.Id == locatedDevice?.Id || (locatedDevice?.TypeId == "dawn.device.spirit_collector" && device.Id == _collectorFocus)) continue;
            string label=type.Name;
            string? icon=device.Status is DawnDeviceStatus.Working?null:DeviceStatusIcon(device.Status);
            string? outputId = device.Output.Amount > 0 ? device.Output.ItemId : null;
            if (outputId is not null)
                label = DawnText.Format("ClaimMapLabel", type.Name, device.Output.Amount);
            else if(icon is not null)
            {
                var recipe=device.RecipeId is string recipeId?_catalog.Recipes.GetValueOrDefault(recipeId):null;
                label=DawnText.Format("DeviceMapStatus",type.Name,DeviceStatusLabel(device,recipe));
            }
            float iconWidth=outputId is not null ? 30 : icon is null ? 0 : 20;
            float labelWidth=UiTextWidth(label,.75f)+iconWidth;
            var bounds=ProjectDeviceBounds(device);
            if(DawnHudLayout.FindWorldCaption(bounds,labelWidth,hud,labelObstacles) is rect caption)
            {
                float labelX=caption.X+4,labelY=caption.Y+2;
                labelObstacles.Add(caption);
                _canvas.Box(caption.X,caption.Y,caption.Width,caption.Height,new col(15,29,33,224),.045f);
                if (outputId is not null)
                {
                    _canvas.Picture("Demo/Dawn/Art/UI/ui_ready_pip_8.png",labelX,labelY+4,8,8,DawnCanvas.Amber,.04f);
                    _canvas.ItemIcon(outputId,labelX+10,labelY,16,16,depth:.04f);
                }
                else if(icon is not null)
                    _canvas.Picture("Demo/Dawn/Art/DeviceStatus/dawn_status_"+icon+".png",labelX,labelY,16,16,depth:.04f);
                _canvas.Text(label,labelX+iconWidth,labelY,.75f,outputId is null ? DawnCanvas.Ink : DawnCanvas.Amber,.04f);
            }
            if(!_linkingMode)continue;
            var input=Project(device.X,device.Y+type.Height*.5);var output=Project(device.X+type.Width,device.Y+type.Height*.5);
            if(type.InputPorts>0) _canvas.Box(input.X-5,input.Y-5,10,10,DawnCanvas.Amber,.04f);
            if(type.OutputPorts>0) _canvas.Box(output.X-5,output.Y-5,10,10,DawnCanvas.Jade,.04f);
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
